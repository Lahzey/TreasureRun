#!/usr/bin/env python3
"""
Loads Treasure Run recordings (JSON Lines, docs/run-recording.md) into a SQLite database for querying.

    python tools/runs/import_runs.py <recordings folder or files...> [--db runs.sqlite] [--catalog docs/treasures.jsonl]
                                     [--balance docs/balance-report.csv]

Standard library only. Re-importing a run replaces it (runs are keyed by their id), so the same folder can be imported
again after new runs were added. Tables and views are described in docs/run-recording.md section 5; the schema is in
SCHEMA below.
"""
import argparse
import csv
import glob
import json
import os
import sqlite3
import sys

SCHEMA = """
CREATE TABLE IF NOT EXISTS runs (
    run_id TEXT PRIMARY KEY, file TEXT, schema INTEGER, mod TEXT, game TEXT, utc TEXT, how TEXT,
    mode TEXT, lanes INTEGER, castle TEXT, monster_mode INTEGER, custom_waves INTEGER, pois INTEGER,
    start_wave INTEGER, max_health REAL, tier_classes TEXT, card_draw INTEGER, card_every INTEGER,
    result TEXT, end_wave INTEGER, end_health REAL, seconds REAL, victory_wave INTEGER,
    automated INTEGER, automated_by TEXT
);
CREATE TABLE IF NOT EXISTS waves (
    run_id TEXT, wave INTEGER, t REAL, stat_factor REAL, gold_start INTEGER, mana INTEGER, max_mana INTEGER,
    health_start REAL, max_health REAL, tower_count INTEGER, treasure_count INTEGER,
    monster_health REAL, monster_armor REAL, monster_shield REAL, monster_speed REAL, monster_castle INTEGER, monster_gold INTEGER,
    how TEXT, seconds REAL, kills INTEGER, leaks INTEGER, castle_damage INTEGER, health_end REAL, gold_end INTEGER, gold_change INTEGER,
    PRIMARY KEY (run_id, wave)
);
CREATE TABLE IF NOT EXISTS towers (
    run_id TEXT, wave INTEGER, idx INTEGER, type TEXT, x REAL, z REAL, y REAL, level INTEGER, damage INTEGER,
    health_mult INTEGER, armor_mult INTEGER, shield_mult INTEGER, interval REAL, range REAL, crit REAL, stun REAL,
    slow REAL, bleed REAL, burn REAL, poison REAL, blast REAL, mana REAL, ascension TEXT,
    PRIMARY KEY (run_id, wave, idx)
);
CREATE TABLE IF NOT EXISTS buildings (run_id TEXT, wave INTEGER, kind TEXT, count INTEGER, PRIMARY KEY (run_id, wave, kind));
CREATE TABLE IF NOT EXISTS owned_treasures (run_id TEXT, wave INTEGER, treasure_id TEXT, copies INTEGER, PRIMARY KEY (run_id, wave, treasure_id));
CREATE TABLE IF NOT EXISTS wave_damage (run_id TEXT, wave INTEGER, source TEXT, damage INTEGER, PRIMARY KEY (run_id, wave, source));
CREATE TABLE IF NOT EXISTS poi_stats (run_id TEXT, wave INTEGER, poi_id TEXT, x INTEGER, y INTEGER, since INTEGER, key TEXT, value REAL, PRIMARY KEY (run_id, wave, poi_id, x, y, key));
CREATE TABLE IF NOT EXISTS routes (run_id TEXT, wave INTEGER, idx INTEGER, xz TEXT, length REAL, PRIMARY KEY (run_id, wave, idx));
CREATE TABLE IF NOT EXISTS picks (
    run_id TEXT, seq INTEGER, wave INTEGER, t REAL, kind TEXT, picked INTEGER, choice_kind TEXT, choice_id TEXT,
    PRIMARY KEY (run_id, seq)
);
CREATE TABLE IF NOT EXISTS offers (
    run_id TEXT, pick_seq INTEGER, slot INTEGER, item_kind TEXT, item_id TEXT, chosen INTEGER,
    PRIMARY KEY (run_id, pick_seq, slot)
);
CREATE TABLE IF NOT EXISTS treasures_gained (run_id TEXT, seq INTEGER, wave INTEGER, t REAL, treasure_id TEXT, rarity TEXT, PRIMARY KEY (run_id, seq));
CREATE TABLE IF NOT EXISTS catalog_treasures (
    id TEXT PRIMARY KEY, name TEXT, rarity TEXT, rarity_rank INTEGER, module TEXT, castle TEXT, exclusion_group TEXT,
    unique_ INTEGER, weight REAL, tags TEXT, description TEXT, mod TEXT
);
CREATE TABLE IF NOT EXISTS catalog_tags (id TEXT, tag TEXT, PRIMARY KEY (id, tag));
CREATE TABLE IF NOT EXISTS balance (
    id TEXT, name TEXT, kind TEXT, grp TEXT, rarity TEXT, points REAL, budget REAL, flag TEXT, early REAL, late REAL,
    peak INTEGER, source TEXT, PRIMARY KEY (grp, id, name)
);

CREATE INDEX IF NOT EXISTS ix_offers_item ON offers (item_kind, item_id);
CREATE INDEX IF NOT EXISTS ix_towers_type ON towers (type);
CREATE INDEX IF NOT EXISTS ix_runs_mode ON runs (mode, lanes, castle);

-- How often each item is taken when it is offered (one pick at most per offer).
CREATE VIEW IF NOT EXISTS pick_rates AS
SELECT o.item_kind, o.item_id, COUNT(*) AS offered, SUM(o.chosen) AS chosen,
       ROUND(1.0 * SUM(o.chosen) / COUNT(*), 3) AS pick_rate,
       c.name, c.rarity, b.points, b.budget
FROM offers o
LEFT JOIN catalog_treasures c ON o.item_kind = 'treasure' AND c.id = o.item_id
LEFT JOIN balance b ON b.id = o.item_id AND b.kind IN ('treasure', 'ascension')
GROUP BY o.item_kind, o.item_id;

-- Each wave with its run's settings, for grouping by mode, lanes and castle.
CREATE VIEW IF NOT EXISTS wave_outcomes AS
SELECT r.run_id, r.mode, r.lanes, r.castle, r.mod, w.*
FROM waves w JOIN runs r USING (run_id);

-- Board strength per wave: towers, levels and investment proxies.
CREATE VIEW IF NOT EXISTS boards AS
SELECT t.run_id, t.wave, COUNT(*) AS towers, ROUND(AVG(t.level), 2) AS avg_level, SUM(t.damage) AS total_damage,
       COUNT(DISTINCT t.type) AS tower_types, SUM(t.ascension IS NOT NULL) AS ascended
FROM towers t GROUP BY t.run_id, t.wave;

-- Where runs end.
CREATE VIEW IF NOT EXISTS run_ends AS
SELECT mode, lanes, castle, automated, result, COUNT(*) AS runs, ROUND(AVG(end_wave), 1) AS avg_end_wave
FROM runs GROUP BY mode, lanes, castle, automated, result;
"""

RUN_TABLES = ["runs", "waves", "towers", "buildings", "owned_treasures", "wave_damage", "poi_stats", "routes", "picks", "offers", "treasures_gained"]


def split_item(item):
    """'card:Ricochet' -> ('card', 'Ricochet'); 'treasure:hoarder' -> ('treasure', 'hoarder')."""
    if item is None:
        return None, None
    kind, _, ident = item.partition(":")
    return (kind, ident) if ident else ("unknown", item)


def route_length(xz):
    total = 0.0
    for i in range(2, len(xz) - 1, 2):
        dx, dz = xz[i] - xz[i - 2], xz[i + 1] - xz[i - 1]
        total += (dx * dx + dz * dz) ** 0.5
    return total


def import_file(db, path):
    events = []
    with open(path, encoding="utf-8") as f:
        for n, line in enumerate(f, 1):
            line = line.strip()
            if not line:
                continue
            try:
                events.append(json.loads(line))
            except json.JSONDecodeError as e:
                print(f"  {os.path.basename(path)}:{n}: skipped a broken line ({e})", file=sys.stderr)
    if not events:
        return None
    run_id = events[0].get("run") or os.path.splitext(os.path.basename(path))[0]
    for table in RUN_TABLES:
        db.execute(f"DELETE FROM {table} WHERE run_id = ?", (run_id,))

    start = next((e for e in events if e.get("event") == "run_start"), {})
    end = next((e for e in reversed(events) if e.get("event") == "run_end"), {})
    victory = next((e for e in events if e.get("event") == "victory"), None)
    automated = next((e for e in events if e.get("event") == "automated"), None)
    automated_by = start.get("automatedBy") or (automated.get("by") if automated else None)
    db.execute("INSERT INTO runs VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)", (
        run_id, os.path.basename(path), start.get("schema"), start.get("mod"), start.get("game"), start.get("utc"), start.get("how"),
        start.get("mode"), start.get("lanes"), start.get("castle"), int(bool(start.get("monsterMode"))),
        int(bool(start.get("customWaves"))), int(bool(start.get("pois"))), start.get("wave"), start.get("maxHealth"),
        json.dumps(start.get("tierClasses")), start.get("cardDraw"), start.get("cardEvery"),
        end.get("result", "open"), end.get("wave"), end.get("health"), end.get("t"), victory.get("wave") if victory else None,
        int(bool(start.get("automated") or end.get("automated") or automated)), automated_by))

    for e in events:
        ev, seq = e.get("event"), e.get("seq")
        if ev == "wave_start":
            w = e["wave"]
            mon = e.get("monsters", {})
            towers = e.get("towers", [])
            treasures = e.get("treasures", [])
            db.execute("""INSERT OR REPLACE INTO waves (run_id, wave, t, stat_factor, gold_start, mana, max_mana, health_start, max_health,
                          tower_count, treasure_count, monster_health, monster_armor, monster_shield, monster_speed, monster_castle, monster_gold)
                          VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)""",
                       (run_id, w, e.get("t"), e.get("statFactor"), e.get("gold"), e.get("mana"), e.get("maxMana"), e.get("health"),
                        e.get("maxHealth"), len(towers), len(treasures), mon.get("health"), mon.get("armor"), mon.get("shield"),
                        mon.get("speed"), mon.get("castle"), mon.get("gold")))
            for i, t in enumerate(towers):
                db.execute("INSERT INTO towers VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)", (
                    run_id, w, i, t.get("type"), t.get("x"), t.get("z"), t.get("y"), t.get("level"), t.get("damage"),
                    t.get("h"), t.get("a"), t.get("s"), t.get("interval"), t.get("range"), t.get("crit"), t.get("stun"),
                    t.get("slow"), t.get("bleed"), t.get("burn"), t.get("poison"), t.get("blast"), t.get("mana"), t.get("ascension")))
            for kind, count in e.get("buildings", {}).items():
                db.execute("INSERT INTO buildings VALUES (?,?,?,?)", (run_id, w, kind, count))
            copies = {}
            for tid in treasures:
                copies[tid] = copies.get(tid, 0) + 1
            for tid, n in copies.items():
                db.execute("INSERT INTO owned_treasures VALUES (?,?,?,?)", (run_id, w, tid, n))
            for i, r in enumerate(e.get("routes", [])):
                xz = r.get("xz", [])
                db.execute("INSERT INTO routes VALUES (?,?,?,?,?)", (run_id, w, i, json.dumps(xz), route_length(xz)))
        elif ev == "wave_end":
            w = e["wave"]
            db.execute("INSERT OR IGNORE INTO waves (run_id, wave) VALUES (?, ?)", (run_id, w))
            db.execute("""UPDATE waves SET how=?, seconds=?, kills=?, leaks=?, castle_damage=?, health_end=?, gold_end=?, gold_change=?
                          WHERE run_id=? AND wave=?""",
                       (e.get("how"), e.get("seconds"), e.get("kills"), e.get("leaks"), e.get("castleDamage"), e.get("health"),
                        e.get("gold"), e.get("goldChange"), run_id, w))
            for source, dmg in e.get("damage", {}).items():
                db.execute("INSERT OR REPLACE INTO wave_damage VALUES (?,?,?,?)", (run_id, w, source, dmg))
            for p in e.get("pois", []):
                for key, value in p.get("data", {}).items():
                    db.execute("INSERT OR REPLACE INTO poi_stats VALUES (?,?,?,?,?,?,?,?)",
                               (run_id, w, p.get("id"), p.get("x"), p.get("y"), p.get("since"), key, value))
        elif ev == "pick":
            ck, cid = split_item(e.get("choice"))
            db.execute("INSERT INTO picks VALUES (?,?,?,?,?,?,?,?)", (run_id, seq, e.get("wave"), e.get("t"), e.get("kind"), e.get("picked"), ck, cid))
            for slot, item in enumerate(e.get("offered", [])):
                ik, iid = split_item(item)
                db.execute("INSERT INTO offers VALUES (?,?,?,?,?,?)", (run_id, seq, slot, ik, iid, int(slot == e.get("picked"))))
        elif ev == "treasure_gained":
            db.execute("INSERT INTO treasures_gained VALUES (?,?,?,?,?,?)", (run_id, seq, e.get("wave"), e.get("t"), e.get("id"), e.get("rarity")))
    return run_id


def import_catalog(db, path):
    if not path or not os.path.exists(path):
        return 0
    db.execute("DELETE FROM catalog_treasures")
    db.execute("DELETE FROM catalog_tags")
    n = 0
    with open(path, encoding="utf-8") as f:
        for line in f:
            if not line.strip():
                continue
            d = json.loads(line)
            db.execute("INSERT INTO catalog_treasures VALUES (?,?,?,?,?,?,?,?,?,?,?,?)", (
                d["id"], d.get("name"), d.get("rarity"), d.get("rarityRank"), d.get("module"), d.get("castle"), d.get("exclusionGroup"),
                int(bool(d.get("unique"))), d.get("weight"), ",".join(d.get("tags") or []), d.get("description"), d.get("mod")))
            for tag in d.get("tags") or []:
                db.execute("INSERT OR IGNORE INTO catalog_tags VALUES (?, ?)", (d["id"], tag))
            n += 1
    return n


def import_balance(db, path):
    if not path or not os.path.exists(path):
        return 0
    db.execute("DELETE FROM balance")
    n = 0
    with open(path, encoding="utf-8") as f:
        for r in csv.DictReader(f):
            def num(k):
                try:
                    return float(r[k])
                except (KeyError, ValueError):
                    return None
            db.execute("INSERT OR REPLACE INTO balance VALUES (?,?,?,?,?,?,?,?,?,?,?,?)", (
                r.get("id"), r.get("name"), r.get("kind"), r.get("group"), r.get("rarity"), num("points"), num("budget"),
                r.get("flag"), num("early"), num("late"), num("peak"), r.get("source")))
            n += 1
    return n


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    root = os.path.normpath(os.path.join(here, "..", ".."))
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("inputs", nargs="+", help="recording files (.jsonl) or folders of them")
    ap.add_argument("--db", default="runs.sqlite", help="SQLite database to create or update (default: runs.sqlite)")
    ap.add_argument("--catalog", default=os.path.join(root, "docs", "treasures.jsonl"), help="treasure catalog (treasuredoc)")
    ap.add_argument("--balance", default=os.path.join(root, "docs", "balance-report.csv"), help="balance report CSV")
    args = ap.parse_args()

    files = []
    for p in args.inputs:
        files += sorted(glob.glob(os.path.join(p, "*.jsonl"))) if os.path.isdir(p) else [p]
    db = sqlite3.connect(args.db)
    # Databases from before the automated flag: add its columns, and rebuild the view that groups by it.
    if db.execute("SELECT name FROM sqlite_master WHERE name = 'runs'").fetchone() and             "automated" not in [r[1] for r in db.execute("PRAGMA table_info(runs)")]:
        db.execute("ALTER TABLE runs ADD COLUMN automated INTEGER")
        db.execute("ALTER TABLE runs ADD COLUMN automated_by TEXT")
        db.execute("DROP VIEW IF EXISTS run_ends")
    db.executescript(SCHEMA)
    with db:
        c = import_catalog(db, args.catalog)
        b = import_balance(db, args.balance)
        runs = [r for r in (import_file(db, f) for f in files) if r]
    print(f"{args.db}: {len(runs)} runs from {len(files)} files, {c} catalog treasures, {b} balance rows")


if __name__ == "__main__":
    main()
