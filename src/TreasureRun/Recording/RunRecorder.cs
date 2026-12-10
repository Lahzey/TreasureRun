using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TreasureRun.Recording
{
    /// <summary>Where a recording's lines go: a file now, a playtest server later (docs/run-recording.md §4).</summary>
    public interface IRunSink : IDisposable
    {
        void Write(string line);
        /// <summary>Where the recording ended up (a path, or a server's id).</summary>
        string Location { get; }
    }

    /// <summary>A JSON Lines file, flushed after every line so a crash keeps everything up to it.</summary>
    internal sealed class FileSink : IRunSink
    {
        private readonly StreamWriter writer;
        public string Location { get; }

        public FileSink(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            Location = path;
            writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(false)) { AutoFlush = true };
        }

        public void Write(string line) => writer.WriteLine(line);
        public void Dispose() => writer.Dispose();
    }

    /// <summary>
    /// Records runs for balancing (docs/run-recording.md): with the setting Recording.Enabled on, every game (normal and
    /// Treasure Run) writes a JSON Lines file to plugins/TreasureRun/recordings: the run's settings, a snapshot of the
    /// board at every wave start (towers with their stats, buildings, gold, mana, castle, treasures, monster upgrades,
    /// routes), each wave's outcome (kills, leaks, castle damage, damage by tower type, length) and every card and
    /// treasure pick with what was offered. No personal data. Its hooks are its own (the mod's combat events only run in
    /// Treasure Run) and do nothing while it is off.
    /// </summary>
    [HarmonyPatch]
    internal static class RunRecorder
    {
        /// <summary>2: every line carries the run id and its sequence number (docs/run-recording.md).</summary>
        public const int Schema = 4;

        private static IRunSink sink;
        private static string runId;
        private static int seq;
        private static float runStartTime;
        private static bool inGame;

        // the wave in progress
        private static bool waveOpen;
        private static int waveNumber, kills, leaks, castleDamage, waveGold0;
        private static float waveStart;
        private static readonly Dictionary<string, long> damage = new Dictionary<string, long>();
        /// <summary>A damage source that replaces the tower type while set (castle mechanics, see <see cref="As"/>).</summary>
        private static string sourceOverride;

        /// <summary>
        /// Records the damage dealt inside the scope under <paramref name="source"/> instead of the tower type the hit
        /// names: castles whose own mechanics deal damage (the Necropolis's minions, the Siege Workshop's cannon) show up
        /// as themselves. Effects that tick later (bleed, burn) stay with vanilla's sources.
        /// </summary>
        public static SourceScope As(string source)
        {
            var scope = new SourceScope(sourceOverride);
            sourceOverride = source;
            return scope;
        }

        public readonly struct SourceScope : IDisposable
        {
            private readonly string previous;
            public SourceScope(string previous) { this.previous = previous; }
            public void Dispose() => sourceOverride = previous;
        }
        private static int lastDraw;

        // automated runs (dev console, scenarios, the autoplay bot): flagged so they can be told apart from played ones
        // automatedNext: set by the console before a game starts; thisGame: the game in progress (recorded or not)
        private static string automatedBy, automatedNext, automatedThisGame;

        public static bool Enabled => ModConfig.RecordingEnabled != null && ModConfig.RecordingEnabled.Value;
        public static bool Recording => sink != null;
        public static string Location => sink?.Location;
        /// <summary>
        /// The run is driven by a tool, not played: the first call writes an <c>automated</c> event (by what, at which
        /// wave), and <c>run_end</c> says so too. Without a recording it waits for the next one.
        /// </summary>
        public static void MarkAutomated(string by)
        {
            if (string.IsNullOrEmpty(by)) return;
            if (!inGame) return; // menu commands
            automatedThisGame = automatedThisGame ?? by;
            if (sink == null || automatedBy != null) return;
            automatedBy = by;
            Write(new Json().Str("event", "automated").Str("by", by).Num("wave", Wave()).Num("t", Now()));
        }

        /// <summary>The next run that starts is automated (the console's start and restart).</summary>
        public static void MarkNextAutomated(string by) => automatedNext = by;

        public static string Folder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "recordings");

        /// <summary>Called once at plugin start.</summary>
        public static void Initialize()
        {
            ModConfig.RecordingEnabled.SettingChanged += (s, e) =>
            {
                if (!Enabled) End("stopped");
                else if (inGame && SpawnManager.instance != null) Begin("joined");
            };
            SceneManager.sceneUnloaded += scene =>
            {
                if (scene.name != TreasureRunMode.GameSceneName) return;
                End("quit");
                inGame = false;
                automatedThisGame = null;
            };
            Treasures.TreasureInventory.TreasureGained += def => Write(new Json().Str("event", "treasure_gained").Num("wave", Wave())
                .Str("id", def.Id).Str("rarity", def.Rarity.ToString()).Num("t", Now()));
        }

        private static int Wave() => SpawnManager.instance != null ? SpawnManager.instance.level : 0;
        private static float Now() => Time.time - runStartTime;

        private static void Write(Json j)
        {
            if (sink == null) return;
            // Every line names its run and its place in it, so lines can be inserted into a database one by one.
            string line = j.Line();
            string head = $"{{\"run\":\"{runId}\",\"seq\":{seq++}";
            line = line.Length > 2 ? head + "," + line.Substring(1) : head + "}";
            try { sink.Write(line); }
            catch (Exception e) { Plugin.Log.LogError("Run recording: write failed, recording stopped: " + e.Message); CloseSink(); }
        }

        // ------------------------------------------------------------------ lifecycle

        private static void Begin(string how)
        {
            if (!Enabled || sink != null) return;
            try
            {
                runId = Guid.NewGuid().ToString("N");
                seq = 0;
                runStartTime = Time.time;
                string castle = Castles.CastleRuntime.Active?.Id ?? "rogue_tower";
                int lanes = GameManager.instance != null ? GameManager.instance.gameMode : 0;
                string mode = TreasureRunMode.Active ? "tr" : "normal";
                string name = $"{DateTime.Now:yyyyMMdd-HHmmss}_{mode}_{lanes}lane_{castle}_{runId.Substring(0, 6)}.jsonl";
                sink = new FileSink(Path.Combine(Folder, name));
                Plugin.Log.LogInfo($"Run recording: {sink.Location}");
            }
            catch (Exception e) { Plugin.Log.LogError("Run recording: could not start: " + e.Message); sink = null; return; }
            automatedBy = automatedThisGame;

            GameManager gm = GameManager.instance;
            SpawnManager sm = SpawnManager.instance;
            Write(new Json().Str("event", "run_start").Num("schema", Schema).Str("mod", Plugin.Version)
                .Str("game", Application.version).Str("utc", DateTime.UtcNow.ToString("o")).Str("how", how)
                .Str("mode", TreasureRunMode.Active ? "tr" : "normal").Num("lanes", gm != null ? gm.gameMode : 0)
                .Str("castle", Castles.CastleRuntime.Active?.Id).Bool("monsterMode", TreasureRunMode.Run?.MonsterMode ?? false)
                .Bool("customWaves", Waves.CustomWaves.Active).Bool("pois", ModConfig.PoiEnabled.Value)
                .Num("wave", Wave()).Num("maxHealth", gm != null ? gm.maxHealth / 10.0 : 0)
                .Nums("tierClasses", sm != null && sm.tierClasses != null ? sm.tierClasses.Select(c => (double)c) : new double[0])
                .Num("cardDraw", CardManager.instance != null ? CardManager.instance.baseCardDraw : 0)
                .Num("cardEvery", sm != null ? sm.cardDrawFrequency : 0)
                .Bool("automated", automatedBy != null).Str("automatedBy", automatedBy));
        }

        private static void End(string result)
        {
            if (sink == null) return;
            if (waveOpen) CloseWave("interrupted");
            Write(new Json().Str("event", "run_end").Str("result", result).Num("wave", Wave()).Num("t", Now())
                .Num("health", GameManager.instance != null ? GameManager.instance.health / 10.0 : 0)
                .Bool("automated", automatedBy != null));
            automatedBy = null;
            Plugin.Log.LogInfo($"Run recording closed ({result}): {sink.Location}");
            CloseSink();
        }

        private static void CloseSink()
        {
            try { sink?.Dispose(); } catch { }
            sink = null;
            waveOpen = false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "Start")]
        private static void GameStartPostfix()
        {
            inGame = true;
            End("quit"); // a recording left open by a restart
            automatedThisGame = automatedNext;
            automatedNext = null;
            Begin("start");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "GameOver")]
        private static void GameOverPostfix() => End("defeat");

        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), nameof(GameManager.Victory))]
        private static void VictoryPostfix() => Write(new Json().Str("event", "victory").Num("wave", Wave()).Num("t", Now()));

        // ------------------------------------------------------------------ waves

        [HarmonyPostfix, HarmonyPatch(typeof(SpawnManager), nameof(SpawnManager.StartNextWave))]
        private static void WaveStartPostfix(SpawnManager __instance)
        {
            if (!Enabled) return;
            if (sink == null) Begin("joined");
            if (sink == null) return;
            if (waveOpen) CloseWave("overlapped");
            try { Snapshot(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Run recording: snapshot failed: " + e); }
            waveOpen = true;
            waveNumber = __instance.level;
            kills = leaks = castleDamage = 0;
            damage.Clear();
            waveStart = Time.time;
            waveGold0 = ResourceManager.instance != null ? ResourceManager.instance.gold : 0;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(SpawnManager), "EndWave")]
        private static void WaveEndPostfix()
        {
            if (waveOpen) CloseWave("cleared");
        }

        private static void CloseWave(string how)
        {
            waveOpen = false;
            ResourceManager rm = ResourceManager.instance;
            Write(new Json().Str("event", "wave_end").Num("wave", waveNumber).Str("how", how).Num("seconds", Time.time - waveStart)
                .Num("kills", kills).Num("leaks", leaks).Num("castleDamage", castleDamage)
                .Num("health", GameManager.instance != null ? GameManager.instance.health / 10.0 : 0)
                .Num("gold", rm != null ? rm.gold : 0).Num("goldChange", rm != null ? rm.gold - waveGold0 : 0)
                .Obj("damage", j => { foreach (var kv in damage.OrderBy(k => k.Key)) j.Num(kv.Key, kv.Value); })
                .Arr("pois", PoiStats(), (j, r) => j.Str("id", r.Id).Num("x", r.X).Num("y", r.Y).Num("since", r.Wave)
                    .Obj("data", d => { foreach (var kv in r.Data.OrderBy(k => k.Key)) d.Num(kv.Key, kv.Value); })));
        }

        /// <summary>Placed Points of Interest and their counters so far (the Wizard's Tower's per-spell damage, casts, gold, ...).</summary>
        private static List<PoiRecord> PoiStats()
        {
            try { return Pois.PoiDirector.Sites.Where(s => s != null && s.Record != null && s.Record.Data.Count > 0).Select(s => s.Record).ToList(); }
            catch (Exception) { return new List<PoiRecord>(); }
        }

        private static void Snapshot(SpawnManager sm)
        {
            GameManager gm = GameManager.instance;
            ResourceManager rm = ResourceManager.instance;
            MonsterManager mm = MonsterManager.instance;
            var towers = UnityEngine.Object.FindObjectsOfType<Tower>().Where(t => t != null && t.gameObject.activeInHierarchy).ToList();
            var buildings = new Dictionary<string, int>();
            foreach (MonoBehaviour b in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
                if (b is IBuildable && !(b is Tower) && b.gameObject.activeInHierarchy)
                {
                    string k = b.GetType().Name;
                    buildings[k] = (buildings.TryGetValue(k, out int n) ? n : 0) + 1;
                }
            var routes = sm.spawnPoints.Where(p => p != null).Select(Route).ToList();
            Write(new Json().Str("event", "wave_start").Num("wave", sm.level).Num("t", Now())
                .Num("statFactor", Waves.CustomWaves.StatFactor(sm.level))
                .Num("gold", rm != null ? rm.gold : 0).Num("mana", rm != null ? rm.mana : 0).Num("maxMana", rm != null ? rm.maxMana : 0)
                .Num("health", gm != null ? gm.health / 10.0 : 0).Num("maxHealth", gm != null ? gm.maxHealth / 10.0 : 0)
                .Arr("towers", towers, (j, t) =>
                {
                    var asc = t.GetComponent<Ascensions.AscendedTower>();
                    Vector3 p = t.transform.position;
                    j.Str("type", t.towerType.ToString()).Num("x", p.x).Num("z", p.z).Num("y", p.y).Num("level", t.level)
                     .Num("damage", t.damage).Num("h", t.healthDamage).Num("a", t.armorDamage).Num("s", t.shieldDamage)
                     .Num("interval", t.rps > 0f ? t.rps : 60.0 / Math.Max(0.001, t.rpm)).Num("range", t.range).Num("crit", t.critChance).Num("stun", t.stunChance)
                     .Num("slow", t.slowPercent).Num("bleed", t.bleedPercent).Num("burn", t.burnPercent).Num("poison", t.poisonPercent)
                     .Num("blast", t.blastRadius).Num("mana", t.consumesMana ? t.finalManaConsumption : 0);
                    if (asc != null && asc.Def != null) j.Str("ascension", asc.Def.Id);
                })
                .Obj("buildings", j => { foreach (var kv in buildings.OrderBy(k => k.Key)) j.Num(kv.Key, kv.Value); })
                .Strs("treasures", TreasureRunMode.Active ? (IEnumerable<string>)TreasureRunMode.Run?.OwnedTreasures ?? new string[0] : new string[0])
                .Obj("monsters", j => j.Num("health", mm?.extraHealthPercentage ?? 0).Num("armor", mm?.extraArmorPercentage ?? 0)
                    .Num("shield", mm?.extraShieldPercentage ?? 0).Num("speed", mm?.speedBonus ?? 0).Num("castle", mm?.extraTowerDamage ?? 0)
                    .Num("gold", mm?.extraGoldDrop ?? 0))
                .Arr("routes", routes, (j, r) => j.Nums("xz", r.SelectMany(v => new double[] { v.x, v.z }))));
        }

        /// <summary>A spawn point's path to the castle: its waypoints, then the castle.</summary>
        internal static List<Vector3> Route(Waypoint start)
        {
            var pts = new List<Vector3>();
            var seen = new HashSet<Waypoint>();
            for (Waypoint w = start; w != null && seen.Add(w); w = w.GetNextWaypoint(false)) pts.Add(w.transform.position);
            pts.Add(GameHelpers.CastlePosition);
            return pts;
        }

        // ------------------------------------------------------------------ combat (only while a wave is open)

        [HarmonyPrefix, HarmonyPatch(typeof(Enemy), nameof(Enemy.TakeDamage)), HarmonyPriority(Priority.Last)]
        private static void TakeDamagePrefix(Enemy __instance, out int __state) =>
            __state = waveOpen && __instance != null ? Mathf.Max(0, __instance.health) + __instance.armor + __instance.shield : -1;

        [HarmonyPostfix, HarmonyPatch(typeof(Enemy), nameof(Enemy.TakeDamage))]
        private static void TakeDamagePostfix(Enemy __instance, TowerType whoHitMe, int __state)
        {
            if (__state < 0 || __instance == null) return;
            int dealt = __state - (Mathf.Max(0, __instance.health) + __instance.armor + __instance.shield);
            if (dealt <= 0) return;
            string k = sourceOverride ?? whoHitMe.ToString();
            damage[k] = (damage.TryGetValue(k, out long v) ? v : 0) + dealt;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Enemy), "Die")]
        private static void DiePrefix(Enemy __instance)
        {
            if (waveOpen && __instance != null && !__instance.dead) kills++;
        }

        /// <summary>First of the AtEnd hooks: a castle may turn a leak into a kill (the Arcane Spire).</summary>
        [HarmonyPrefix, HarmonyPatch(typeof(Enemy), nameof(Enemy.AtEnd)), HarmonyPriority(Priority.First)]
        private static void AtEndPrefix(Enemy __instance)
        {
            if (!waveOpen || __instance == null || __instance.dead) return;
            leaks++;
            castleDamage += __instance.damageToTower + (MonsterManager.instance != null ? MonsterManager.instance.extraTowerDamage : 0);
        }

        // ------------------------------------------------------------------ picks

        [HarmonyPrefix, HarmonyPatch(typeof(CardManager), nameof(CardManager.DrawCards), new[] { typeof(int) })]
        private static void DrawCardsPrefix(int numb)
        {
            lastDraw = numb;
            lastDrawBlueprint = Waves.BlueprintOffer.Drawing;
        }

        /// <summary>The open card draw is a blueprint's (unlocks only), not a level-up.</summary>
        private static bool lastDrawBlueprint;

        [HarmonyPrefix, HarmonyPatch(typeof(CardManager), nameof(CardManager.ActivateCard)), HarmonyPriority(Priority.First)]
        private static void ActivateCardPrefix(CardManager __instance, int index)
        {
            if (sink == null) return;
            try
            {
                string kind;
                var offered = new List<string>();
                if (TreasureRunMode.Active && UI.TreasureOfferUI.IsShowing)
                {
                    kind = "treasure_offer";
                    offered.AddRange(UI.TreasureOfferUI.CurrentOffer.Select(d => "treasure:" + d.Id));
                }
                else
                {
                    kind = lastDrawBlueprint ? "blueprint" : "level_up";
                    for (int i = 0; i < Mathf.Min(lastDraw, __instance.cards.Length); i++)
                    {
                        Treasures.TreasureDef t = TreasureRunMode.Active ? UI.LevelUpTreasureSlots.Get(i) : null;
                        offered.Add(t != null ? "treasure:" + t.Id : "card:" + (__instance.cards[i] != null ? __instance.cards[i].title : "?"));
                    }
                }
                Write(new Json().Str("event", "pick").Str("kind", kind).Num("wave", Wave()).Num("t", Now())
                    .Strs("offered", offered).Num("picked", index)
                    .Str("choice", index >= 0 && index < offered.Count ? offered[index] : null));
            }
            catch (Exception e) { Plugin.Log.LogError("Run recording: pick failed: " + e.Message); }
        }
    }
}
