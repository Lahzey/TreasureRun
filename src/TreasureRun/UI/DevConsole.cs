using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TreasureRun.Cards;
using TreasureRun.Castles;
using TreasureRun.Core;
using TreasureRun.Treasures;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TreasureRun.UI
{
    /// <summary>
    /// Cheat / dev command line (only with Debug.DebugTools enabled).
    ///  - In game: toggle with § (or ` / F10), type a command, Enter. Up/Down = history. "help" lists commands.
    ///  - Remote: every line written to &lt;plugin&gt;/console/in.txt is executed (the file is then deleted), and the
    ///    output is appended to console/out.txt followed by "#done &lt;command&gt;". Lets tools drive the game.
    /// </summary>
    internal sealed class DevConsole : MonoBehaviour
    {
        private sealed class Command
        {
            public string Name, Usage, Help;
            public bool NeedsGame;
            public Action<string[]> Run;
        }

        private static readonly Dictionary<string, Command> commands = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> lines = new List<string>();
        private static StringBuilder capture;

        private static bool open;
        /// <summary>The console window is open (its text field takes the keys).</summary>
        public static bool IsOpen => open;
        private bool focus;
        private string input = "";
        private readonly List<string> history = new List<string>();
        private int historyIndex;
        private Vector2 scroll;
        private GUIStyle logStyle;
        private float pollTimer;

        public static bool GodMode { get; private set; }

        /// <summary>The console folder (in.txt, out.txt and reports).</summary>
        internal static string ConsoleDir => Dir;

        private static string Dir
        {
            get
            {
                string dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "console");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private void Awake()
        {
            RegisterAll();
            if (ModConfig.DebugTools.Value)
            {
                Application.runInBackground = true; // remote commands keep working without focus
                try { File.Delete(Path.Combine(Dir, "in.txt")); } catch { /* ignore */ }
            }
        }

        // ------------------------------------------------------------------ input

        private void Update()
        {
            if (!ModConfig.DebugTools.Value) return;

            pollTimer -= Time.unscaledDeltaTime;
            if (pollTimer <= 0f)
            {
                pollTimer = 0.25f;
                PollFile();
            }
        }

        private void PollFile()
        {
            string path = Path.Combine(Dir, "in.txt");
            if (!File.Exists(path)) return;
            string[] cmds;
            try
            {
                cmds = File.ReadAllLines(path);
                File.Delete(path);
            }
            catch (IOException) { return; } // still being written

            var output = new StringBuilder();
            foreach (string raw in cmds)
            {
                string cmd = raw.Trim();
                if (cmd.Length == 0) continue;
                capture = new StringBuilder();
                Execute(cmd, fromFile: true);
                output.Append(capture).Append("#done ").AppendLine(cmd);
                capture = null;
            }
            try { File.AppendAllText(Path.Combine(Dir, "out.txt"), output.ToString()); }
            catch (Exception e) { Plugin.Log.LogWarning($"Console output failed: {e.Message}"); }
        }

        private void OnGUI()
        {
            if (!ModConfig.DebugTools.Value) return;
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.character == '§' || e.character == '`' || e.keyCode == KeyCode.F10 || e.keyCode == KeyCode.BackQuote))
            {
                open = !open;
                focus = open;
                e.Use();
                return;
            }
            if (!open) return;

            if (logStyle == null)
                logStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = false };

            float h = Mathf.Min(420f, Screen.height * 0.45f);
            GUI.Box(new Rect(0, 0, Screen.width, h), GUIContent.none);
            GUI.Box(new Rect(0, 0, Screen.width, h), GUIContent.none);
            GUILayout.BeginArea(new Rect(8, 6, Screen.width - 16, h - 12));
            scroll = GUILayout.BeginScrollView(scroll);
            int from = Mathf.Max(0, lines.Count - 300);
            for (int i = from; i < lines.Count; i++) GUILayout.Label(lines[i], logStyle);
            GUILayout.EndScrollView();

            if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "TR_Console")
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    string cmd = input.Trim();
                    input = "";
                    if (cmd.Length > 0)
                    {
                        history.Add(cmd);
                        historyIndex = history.Count;
                        Execute(cmd);
                        scroll.y = float.MaxValue;
                    }
                    e.Use();
                }
                else if (e.keyCode == KeyCode.UpArrow && history.Count > 0)
                {
                    historyIndex = Mathf.Max(0, historyIndex - 1);
                    input = history[historyIndex];
                    e.Use();
                }
                else if (e.keyCode == KeyCode.DownArrow && history.Count > 0)
                {
                    historyIndex = Mathf.Min(history.Count, historyIndex + 1);
                    input = historyIndex < history.Count ? history[historyIndex] : "";
                    e.Use();
                }
                else if (e.keyCode == KeyCode.Escape)
                {
                    open = false;
                    e.Use();
                }
            }

            GUI.SetNextControlName("TR_Console");
            input = GUILayout.TextField(input, GUILayout.Height(26));
            GUILayout.EndArea();
            if (focus)
            {
                GUI.FocusControl("TR_Console");
                focus = false;
            }
        }

        // ------------------------------------------------------------------ execution

        public static void Print(string text)
        {
            foreach (string l in text.Split('\n'))
            {
                lines.Add(l);
                capture?.AppendLine(l);
            }
            Plugin.Log.LogInfo("[Console] " + text);
            // Output outside a file command (e.g. from a running scenario) goes to out.txt directly.
            if (capture == null)
            {
                try { File.AppendAllText(Path.Combine(Dir, "out.txt"), text + Environment.NewLine); } catch { /* ignore */ }
            }
            if (lines.Count > 1000) lines.RemoveRange(0, lines.Count - 1000);
        }

        /// <summary>Commands that only read or show things: typed in the in-game console, they leave a run unflagged.</summary>
        private static readonly HashSet<string> ReadOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "help", "state", "cards", "buildings", "balance", "treasuredoc", "shot", "zoom", "active", "bounds", "dump",
            "cells", "planes", "castleinfo", "closeui", "speed",
            // autoplay marks its runs itself
        };

        /// <summary>
        /// Runs a console command. Every command from the command file (in.txt, how tools drive the game), and every
        /// command typed in that changes the game, flags the run as automated in its recording (RunRecorder).
        /// </summary>
        public static void Execute(string commandLine, bool fromFile = false)
        {
            lines.Add("> " + commandLine);
            string[] parts = Tokenize(commandLine);
            if (parts.Length == 0) return;
            if (!commands.TryGetValue(parts[0], out Command cmd))
            {
                Print($"Unknown command '{parts[0]}'. Type 'help'.");
                return;
            }
            if (cmd.NeedsGame && GameManager.instance == null)
            {
                Print("Only available in a game.");
                return;
            }
            bool readOnly = ReadOnly.Contains(cmd.Name) || (cmd.Name == "waves" && (parts.Length < 2 || parts[1] == "list" || parts[1] == "show" || parts[1] == "state"));
            if (fromFile || !readOnly) Recording.RunRecorder.MarkAutomated(fromFile ? "console file" : "console: " + cmd.Name);
            if (cmd.Name == "start" || cmd.Name == "restart") Recording.RunRecorder.MarkNextAutomated(fromFile ? "console file" : "console: " + cmd.Name);
            try { cmd.Run(parts.Skip(1).ToArray()); }
            catch (Exception e) { Print($"Error: {e.Message}"); Plugin.Log.LogError(e); }
        }

        private static string[] Tokenize(string s)
        {
            var result = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            foreach (char c in s)
            {
                if (c == '"') { quoted = !quoted; continue; }
                if (char.IsWhiteSpace(c) && !quoted)
                {
                    if (cur.Length > 0) { result.Add(cur.ToString()); cur.Clear(); }
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0) result.Add(cur.ToString());
            return result.ToArray();
        }

        internal static void Add(string name, string usage, string help, bool needsGame, Action<string[]> run)
        {
            commands[name] = new Command { Name = name, Usage = usage, Help = help, NeedsGame = needsGame, Run = run };
        }

        /// <summary>"+5" / "-5" are relative to current, "5" absolute.</summary>
        private static int Amount(string arg, int current)
        {
            if (arg.StartsWith("+") || arg.StartsWith("-")) return current + Number(arg);
            return Number(arg);
        }

        /// <summary>An integer with an optional k (thousand) or m (million) suffix: "10k", "-2.5k", "1m".</summary>
        private static int Number(string arg)
        {
            arg = arg.Trim();
            double factor = 1;
            char last = char.ToLowerInvariant(arg[arg.Length - 1]);
            if (last == 'k') factor = 1_000;
            else if (last == 'm') factor = 1_000_000;
            if (factor > 1) arg = arg.Substring(0, arg.Length - 1);
            double v = double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture) * factor;
            return (int)System.Math.Round(System.Math.Max(int.MinValue, System.Math.Min(int.MaxValue, v)));
        }

        private static string Arg(string[] a, int i, string fallback = null) => i < a.Length ? a[i] : fallback;
        private static string Rest(string[] a, int from) => string.Join(" ", a.Skip(from));

        // ------------------------------------------------------------------ commands

        private static void RegisterAll()
        {
            if (commands.Count > 0) return;
            Debugging.AgentCommands.Register();

            Add("help", "help [filter]", "Lists commands.", false, a =>
            {
                string f = Arg(a, 0, "");
                foreach (Command c in commands.Values.OrderBy(c => c.Name))
                    if (c.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0)
                        Print($"{c.Usage,-34} {c.Help}");
            });

            Add("state", "state", "Dumps the current game state.", false, a => Print(StateText()));

            Add("config", "config [key] [value]", "Lists mod settings, or shows/sets one (key: name or part of it).", false, a =>
            {
                var entries = ModConfig.File.Keys.Select(k => ModConfig.File[k])
                    .Where(e => a.Length == 0 || Matches(e.Definition.Key, a[0])).ToList();
                if (a.Length >= 2)
                {
                    if (entries.Count != 1) { Print($"{entries.Count} settings match '{a[0]}'; be more specific."); return; }
                    string value = Rest(a, 1);
                    if (entries[0].SettingType == typeof(bool))
                        value = value == "1" || value.Equals("on", StringComparison.OrdinalIgnoreCase) ? "true"
                              : value == "0" || value.Equals("off", StringComparison.OrdinalIgnoreCase) ? "false" : value;
                    entries[0].SetSerializedValue(value);
                }
                foreach (var e in entries) Print($"{e.Definition.Section}.{e.Definition.Key} = {e.GetSerializedValue()}");
            });

            Add("gold", "gold <n|+n|-n> (10k, 1.5m)", "Sets or changes gold (bypasses gold multipliers).", true, a =>
            {
                ResourceManager rm = ResourceManager.instance;
                rm.gold = Amount(Arg(a, 0, "+1000"), rm.gold);
                rm.AddMoney(0);
                Print($"Gold: {rm.gold}");
            });

            Add("health", "health <n|+n|-n>", "Sets current castle health (displayed points).", true, a =>
            {
                GameManager gm = GameManager.instance;
                gm.health = Mathf.Clamp(Amount(Arg(a, 0, "+1"), gm.health / 10) * 10, 0, gm.maxHealth);
                gm.healthLoss = gm.health;
                gm.SetHealthBar();
                Print($"Health: {gm.health / 10}/{gm.maxHealth / 10}");
            });

            Add("maxhealth", "maxhealth <n|+n|-n>", "Sets max castle health (raw, ignores castle rules).", true, a =>
            {
                GameManager gm = GameManager.instance;
                gm.maxHealth = Mathf.Max(10, Amount(Arg(a, 0, "+1"), gm.maxHealth / 10) * 10);
                gm.health = Mathf.Min(gm.health, gm.maxHealth);
                gm.healthLoss = gm.health;
                gm.SetHealthBar();
                Print($"Health: {gm.health / 10}/{gm.maxHealth / 10}");
            });

            Add("mana", "mana <n|+n|-n>", "Sets current mana.", true, a =>
            {
                ResourceManager rm = ResourceManager.instance;
                rm.mana = Mathf.Clamp(Amount(Arg(a, 0, "+100"), rm.mana), 0, rm.maxMana);
                rm.SetManaBar();
                Print($"Mana: {rm.mana}/{rm.maxMana}");
            });

            Add("maxmana", "maxmana <n|+n|-n>", "Sets max mana.", true, a =>
            {
                ResourceManager rm = ResourceManager.instance;
                rm.maxMana = Mathf.Max(0, Amount(Arg(a, 0, "+100"), rm.maxMana));
                rm.mana = Mathf.Min(rm.mana, rm.maxMana);
                rm.SetManaBar();
                Print($"Mana: {rm.mana}/{rm.maxMana}");
            });

            Add("god", "god", "Toggles castle invulnerability.", false, a =>
            {
                GodMode = !GodMode;
                Print($"God mode {(GodMode ? "on" : "off")}.");
            });

            Add("speed", "speed <x>", "Sets the time scale (0 pauses).", false, a =>
            {
                Time.timeScale = float.Parse(Arg(a, 0, "1"), System.Globalization.CultureInfo.InvariantCulture);
                Print($"Time scale {Time.timeScale}.");
            });

            Add("wave", "wave [tileIndex]", "Places a new tile (starting the next wave) or starts the wave directly.", true, a =>
            {
                if (SpawnManager.instance.combat) { Print("A wave is already running."); return; }
                TileSpawnLocation[] spots = UnityEngine.Object.FindObjectsOfType<TileSpawnLocation>();
                int idx = int.Parse(Arg(a, 0, "0"));
                if (spots.Length > 0)
                {
                    spots[Mathf.Clamp(idx, 0, spots.Length - 1)].SpawnTile();
                    Print($"Tile placed ({spots.Length} spots), wave {SpawnManager.instance.level} started.");
                }
                else
                {
                    SpawnManager.instance.StartNextWave();
                    Print($"Wave {SpawnManager.instance.level} started.");
                }
            });

            Add("autoplay", "autoplay [seed] [speed] [runs] [random] [randompicks] [h=<per wave>] | off | status | placement",
                "A bot plays whole runs (no god mode): towers near the path, rated picks, prints each wave. random: random placement; " +
                "randompicks: random cards and treasures; h=0.02: its towers deal 2% more damage per wave.", true, a =>
            {
                if (a.Length > 0 && a[0] == "off") { Debugging.AutoPlayer.Stop("by command"); return; }
                if (a.Length > 0 && a[0] == "status") { Print(Debugging.AutoPlayer.Status()); return; }
                if (a.Length > 0 && a[0] == "placement") { Print(Debugging.AutoPlayer.Placement()); return; }
                if (GodMode) Execute("god");
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var nums = a.Where(x => !x.Contains("=") && x != "random" && x != "randompicks").ToArray();
                string h = a.FirstOrDefault(x => x.StartsWith("h="));
                Debugging.AutoPlayer.Begin(int.Parse(Arg(nums, 0, "1")), float.Parse(Arg(nums, 1, "3"), ci), int.Parse(Arg(nums, 2, "1")),
                    a.Contains("random"), a.Contains("randompicks"), h != null ? float.Parse(h.Substring(2), ci) : 0f);
            });

            Add("killall", "killall", "Kills every enemy (with gold and drops).", true, a =>
            {
                Enemy[] all = SpawnManager.instance.currentEnemies.Where(e => e != null && !e.dead).ToArray();
                foreach (Enemy e in all) e.Die();
                Print($"Killed {all.Length} enemies.");
            });

            Add("level", "level <n>", "Sets the current level (the next wave is n+1).", true, a =>
            {
                SpawnManager.instance.level = int.Parse(Arg(a, 0, "1"));
                Print($"Level {SpawnManager.instance.level}.");
            });

            Add("treasure", "treasure <id|name> [count]", "Grants a treasure (Treasure Run).", true, a =>
            {
                if (!TreasureRunMode.Active) { Print("Not a Treasure Run."); return; }
                int count = 1;
                string query = Rest(a, 0);
                if (a.Length > 1 && int.TryParse(a[a.Length - 1], out int n)) { count = n; query = Rest(a.Take(a.Length - 1).ToArray(), 0); }
                TreasureDef def = FindTreasure(query);
                if (def == null) { Print($"No treasure matches '{query}'."); return; }
                for (int i = 0; i < count; i++) TreasureInventory.Grant(def);
                Print($"Granted {def.Name} x{count}.");
            });

            Add("treasures", "treasures [filter]", "Lists treasures (* = owned, - = unavailable now).", false, a =>
            {
                string f = Rest(a, 0);
                foreach (TreasureDef d in TreasureRegistry.All.Where(d => f.Length == 0 || Matches(d.Id, f) || Matches(d.Name, f)))
                {
                    string mark = TreasureInventory.Owns(d.Id) ? "*" : TreasureRunMode.Active && !TreasureDraft.IsOfferable(d) ? "-" : " ";
                    Print($"{mark} {d.Id,-24} {d.Rarity,-10} {d.Name}{(d.Castle != null ? $"  [{d.Castle}]" : "")}");
                }
            });

            Add("cards", "cards [all] [filter]", "Lists the drawable card pool (or all cards in the scene).", true, a =>
            {
                bool all = Arg(a, 0) == "all";
                string f = Rest(a, all ? 1 : 0);
                IEnumerable<UpgradeCard> list = all
                    ? Resources.FindObjectsOfTypeAll<UpgradeCard>().Where(c => c.gameObject.scene.IsValid())
                    : CardManager.instance.availableCards;
                foreach (UpgradeCard c in list.Where(c => c != null && Matches(c.title, f)).OrderBy(c => c.title))
                    Print($"{(CardRules.IsDrawable(c) ? " " : "x")} {c.title,-30} {c.GetType().Name}");
            });

            Add("card", "card <title>", "Picks a card as if chosen in a level-up (no UI).", true, a =>
            {
                string q = Rest(a, 0);
                UpgradeCard card = CardManager.instance.availableCards.FirstOrDefault(c => c != null && string.Equals(c.title, q, StringComparison.OrdinalIgnoreCase))
                                   ?? CardManager.instance.availableCards.FirstOrDefault(c => c != null && Matches(c.title, q))
                                   ?? Resources.FindObjectsOfTypeAll<UpgradeCard>().FirstOrDefault(c => c.gameObject.scene.IsValid() && Matches(c.title, q));
                if (card == null) { Print($"No card matches '{q}'."); return; }
                CardRules.Grant(card);
                Print($"Picked {card.title}.");
            });

            Add("draw", "draw [n]", "Opens a level-up card draw.", true, a =>
            {
                if (a.Length > 0) CardManager.instance.DrawCards(int.Parse(a[0])); else CardManager.instance.DrawCards();
                Print("Drawing cards.");
            });

            Add("offer", "offer [size | id id ...]", "Opens a treasure offer (Treasure Run): rolled, or exactly the given treasures.", true, a =>
            {
                if (!TreasureRunMode.Active) { Print("Not a Treasure Run."); return; }
                if (a.Length == 0 || int.TryParse(a[0], out _))
                {
                    TreasureOfferUI.RequestOffer(int.Parse(Arg(a, 0, "0")));
                    Print("Treasure offer requested.");
                    return;
                }
                var defs = a.Select(FindTreasure).Where(d => d != null).ToList();
                if (defs.Count == 0) { Print("No treasure matches."); return; }
                TreasureOfferUI.RequestFixed(defs);
                Print("Offer: " + string.Join(", ", defs.Select(d => d.Name)));
            });

            Add("pick", "pick <slot>", "Clicks card slot n (0-based) of the open card panel.", true, a =>
            {
                CardManager.instance.ActivateCard(int.Parse(Arg(a, 0, "0")));
                Print("Picked slot.");
            });

            Add("buildings", "buildings", "Lists buildable prefabs (from all build buttons, locked ones too).", true, a =>
            {
                foreach (var b in BuildPrefabs()) Print($"{b.Key,-28} {b.Value.Value?.currentPrice}g");
            });

            Add("build", "build <name> <x> <z> [free=1]", "Builds at a grid cell (world x/z, castle = 0,0). Free unless free=0.", true, a =>
            {
                int x = int.Parse(Arg(a, 1, "2")), z = int.Parse(Arg(a, 2, "0"));
                BuildAt(Arg(a, 0, ""), x, z, Arg(a, 3, "1") == "0", out string message);
                Print(message);
            });

            Add("bench", "bench [ascension ids or tower types]", "Measures ascensions against their plain tower (#bench lines; scenario ascension-bench).", true, a =>
            {
                Debugging.AscensionBenchScenario.Only.Clear();
                Debugging.AscensionBenchScenario.Only.AddRange(a);
                Debugging.Scenarios.Start("ascension-bench");
            });
            Add("perf", "perf start | report | reset | stop | stress [wave] [towers] [seconds] [speed] [toughness] | bars [count] [modes: vanilla shared none]",
                "Frame profiler: times every Update of the game and the mod (#perf lines). stress: a late wave on a busy map, measured.", false, a =>
            {
                string sub = Arg(a, 0, "report");
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                switch (sub)
                {
                    case "start": Print(Debugging.FrameProfiler.Start()); break;
                    case "reset": Debugging.FrameProfiler.Reset(); Print("Profiler counters cleared."); break;
                    case "stop": Print(Debugging.FrameProfiler.Report()); Debugging.FrameProfiler.Stop(); break;
                    case "cap":
                        UI.HealthBarSegments.Enabled = Arg(a, 1, "1") != "0";
                        Print($"Health bar segment cap {(UI.HealthBarSegments.Enabled ? "on" : "off")} (monsters spawned from now on).");
                        break;
                    case "segments":
                    {
                        // Health bar segments (tiles) of the monsters now: maxHp in bar units.
                        var segs = SpawnManager.instance.currentEnemies.Where(e => e != null && e.healthBar != null)
                            .Select(e => (name: e.gameObject.name, seg: e.healthBar.maxHp)).OrderBy(x => x.seg).ToList();
                        if (segs.Count == 0) { Print("No monsters."); break; }
                        Print($"#segments {segs.Count} monsters: min {segs[0].seg:0.#}, median {segs[segs.Count / 2].seg:0.#}, max {segs[segs.Count - 1].seg:0.#} ({segs[segs.Count - 1].name}); " +
                              string.Join(", ", segs.GroupBy(x => x.name.Replace("(Clone)", "")).Select(g => $"{g.Key} {g.Average(x => x.seg):0.#}")));
                        break;
                    }
                    case "bars":
                        if (a.Length > 1) Debugging.HealthBarBenchScenario.Count = int.Parse(a[1]);
                        if (a.Length > 2) Debugging.HealthBarBenchScenario.Modes = a.Skip(2).ToArray();
                        Debugging.Scenarios.Start("perf-bars");
                        break;
                    case "stress":
                        if (a.Length > 1) Debugging.PerfStressScenario.Wave = int.Parse(a[1]);
                        if (a.Length > 2) Debugging.PerfStressScenario.Towers = int.Parse(a[2]);
                        if (a.Length > 3) Debugging.PerfStressScenario.Seconds = float.Parse(a[3], ci);
                        if (a.Length > 4) Debugging.PerfStressScenario.Speed = float.Parse(a[4], ci);
                        if (a.Length > 5) Debugging.PerfStressScenario.Toughness = float.Parse(a[5], ci);
                        Debugging.Scenarios.Start("perf-stress");
                        break;
                    default: Print(Debugging.FrameProfiler.Report()); break;
                }
            });
            Add("scenario", "scenario [name|all]","Runs in-game test scenarios (results in out.txt); no name lists them.", true, a =>
            {
                if (a.Length == 0)
                {
                    foreach (Debugging.Scenario sc in Debugging.Scenarios.All) Print($"{sc.Name,-24} {sc.Description}");
                    return;
                }
                Debugging.Scenarios.Start(a[0]);
            });

            Add("sound", "sound <name> [volume]", "Plays a mod sound (sounds folder, e.g. ui/ascension_pick) at the camera target.", false, a =>
            {
                Audio.SoundLibrary.ClearCache();
                Audio.SoundLibrary.PlayUi(Arg(a, 0, "ui/ascension_pick"), float.Parse(Arg(a, 1, "1"), System.Globalization.CultureInfo.InvariantCulture));
                AudioClip clip = Audio.SoundLibrary.Get(Arg(a, 0, "ui/ascension_pick"));
                Print(clip != null ? $"Playing {clip.name}: {clip.length:0.00} s, {clip.channels} ch, {clip.frequency} Hz." : "Sound not found.");
            });

            Add("restart", "restart", "Reloads the game scene with the current settings (castle, lanes, mode).", false, a =>
            {
                Time.timeScale = 1f;
                Print("Restarting.");
                LevelLoader.instance.LoadLevel("GameScene");
            });

            Add("castle", "castle [id]", "Lists castles or selects one for the next game.", false, a =>
            {
                if (a.Length == 0)
                {
                    foreach (CastleDef c in CastleRegistry.All)
                        Print($"{(CastleRuntime.Selected == c ? "*" : " ")} {c.Id,-18} {c.Name}{(CastleRuntime.Active == c ? "  (active)" : "")}");
                    return;
                }
                CastleDef def = CastleRegistry.All.FirstOrDefault(c => Matches(c.Id, a[0]) || Matches(c.Name, Rest(a, 0)));
                if (def == null) { Print("Unknown castle."); return; }
                CastleRuntime.Selected = def;
                Print($"Selected {def.Name}.");
            });

            Add("start", "start [lanes] [castle] [tr|normal]", "Starts a new game from anywhere.", false, a =>
            {
                int lanes = Mathf.Clamp(int.Parse(Arg(a, 0, PlayerPrefs.GetInt("GameMode", 1).ToString())), 1, 4);
                PlayerPrefs.SetInt("GameMode", lanes);
                if (a.Length > 1)
                {
                    CastleDef def = CastleRegistry.All.FirstOrDefault(c => Matches(c.Id, a[1]));
                    if (def != null) CastleRuntime.Selected = def;
                }
                if (a.Length > 2) TreasureRunMode.Selected = a[2] != "normal";
                Time.timeScale = 1f;
                Print($"Starting: {lanes} lanes, {CastleRuntime.Selected.Name}, {(TreasureRunMode.Selected ? "Treasure Run" : "normal")}.");
                LevelLoader.instance.LoadLevel("GameScene");
            });

            Add("menu", "menu", "Returns to the main menu.", false, a =>
            {
                Time.timeScale = 1f;
                LevelLoader.instance.LoadLevel("MainMenu");
                Print("Loading main menu.");
            });

            Add("shot", "shot [name]", "Saves a screenshot to <plugin>/screens/<name>.png.", false, a =>
            {
                string dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "screens");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, Arg(a, 0, "shot") + ".png");
                ScreenCapture.CaptureScreenshot(file);
                Print($"Screenshot: {file}");
            });

            Add("chest", "chest [x] [z]", "Drops a treasure chest (default next to the castle).", true, a =>
            {
                GameObject prefab = SpawnManager.instance.treasureChest;
                Vector3 pos = new Vector3(float.Parse(Arg(a, 0, "2")), 0.4f, float.Parse(Arg(a, 1, "-2")));
                UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity);
                Print("Chest dropped.");
            });

            Add("enemies", "enemies", "Lists the current enemies.", true, a =>
            {
                foreach (var g in SpawnManager.instance.currentEnemies.Where(e => e != null).GroupBy(e => e.name.Replace("(Clone)", "")))
                    Print($"{g.Count(),3} x {g.Key}  (hp {g.First().health})");
                Print($"Total {SpawnManager.instance.currentEnemies.Count}.");
            });

            Add("find", "find <name>", "Lists scene objects whose name contains the text (with position and layer).", false, a =>
            {
                string q = Rest(a, 0);
                int n = 0;
                foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (!go.scene.IsValid() || !Matches(go.name, q)) continue;
                    Print($"{PathOf(go.transform)}  pos {go.transform.position}  layer {LayerMask.LayerToName(go.layer)}  {(go.activeInHierarchy ? "" : "(inactive)")}");
                    if (++n >= 40) { Print("..."); break; }
                }
            });

            Add("dump", "dump <objectName> [depth=6]", "Dumps an object's hierarchy: components, layers, meshes, materials, colliders, waypoint links.", false, a =>
            {
                int depth = a.Length > 1 && int.TryParse(a[a.Length - 1], out int d) ? d : 6;
                string q = a.Length > 1 && int.TryParse(a[a.Length - 1], out _) ? Rest(a.Take(a.Length - 1).ToArray(), 0) : Rest(a, 0);
                GameObject go = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.activeInHierarchy && g.name == q)
                                ?? Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && Matches(g.name, q));
                if (go == null) { Print("Not found."); return; }
                Debugging.ObjectDump.Write(go.transform, depth, Print);
            });

            Add("waves", "waves [list | show <n> | jump <n>]",
                "Custom Treasure Run waves (docs/custom-waves-plan.md): the book for this run's tier classes, one wave in full, or jump so wave n comes next.", true, a =>
            {
                string sub = Arg(a, 0, "list").ToLowerInvariant();
                if (!Waves.CustomWaves.Active) { Print("Custom waves are off (Treasure Run with Waves.Custom on)."); return; }
                if (sub == "state")
                {
                    SpawnManager s = SpawnManager.instance;
                    int nulls = s.currentEnemies.Count(e => e == null), dead = s.currentEnemies.Count(e => e != null && e.dead);
                    Print($"level {s.level}, combat {s.combat}, enemiesLeftToSpawn {s.enemiesLeftToSpawn}, custom spawner running {Waves.WaveSpawner.Spawning}, " +
                          $"current enemies {s.currentEnemies.Count} ({nulls} destroyed, {dead} dead), levelTime {s.levelTime:0.0}, time scale {Time.timeScale}, game over {GameManager.instance.gameOver}, health {GameManager.instance.health}");
                    return;
                }
                if (sub == "gold")
                {
                    Waves.CustomWaves.DevGold = a.Length > 1 ? double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 1;
                    Print($"Development kill gold multiplier x{Waves.CustomWaves.DevGold} (from the next spawn on).");
                    return;
                }
                if (sub == "factor")
                {
                    Waves.CustomWaves.DevFactor = a.Length > 1 ? double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 1;
                    Print($"Development stat factor multiplier x{Waves.CustomWaves.DevFactor} (from the next spawn on).");
                    return;
                }
                if (sub == "jump")
                {
                    int n = Mathf.Clamp(int.Parse(Arg(a, 1, "1")), 1, Waves.WaveBookLogic.LastWave);
                    SpawnManager.instance.level = n - 1;
                    Print($"Wave {n} comes next.");
                    return;
                }
                if (sub == "show")
                {
                    int n = int.Parse(Arg(a, 1, (SpawnManager.instance.level + 1).ToString()));
                    Waves.ResolvedWave r = Waves.CustomWaves.Resolve(n);
                    if (r == null) { Print($"No custom wave {n}."); return; }
                    Print(Waves.CustomWaves.Describe(r, next: false, rich: false));
                    Print($"toughness {r.Toughness:0} (target {r.Target:0}), gold {r.Gold:0}, {r.Count} monsters over {r.Length:0.#} s, rush {r.Rush:0.0}");
                    return;
                }
                var sb = new StringBuilder($"Custom waves, classes {Waves.CustomWaves.Classes}:\n");
                foreach (Waves.Wave w in Waves.WaveBookLogic.Waves)
                {
                    Waves.ResolvedWave r = w.Resolve(Waves.CustomWaves.Classes, Waves.CustomWaves.Lanes);
                    sb.AppendLine($"{w.Number,2} {w.Kind,-8} {w.Name ?? "",-15} x{Waves.WaveCurve.WavePressure(w.Number, w.Pressure):0.00}  {r.Count,4} monsters  {r.Length,5:0} s  {string.Join(", ", r.Groups.Select(g => g.Count + " " + g.Monster))}");
                }
                Print(sb.ToString().TrimEnd());
            });

            Add("poi", "poi [list | omen <id> [all] | next <id> | exits <L|T|R|LT|LR|TR|LTR> | rate <0-15> | shop | buy <slot> | sell <id> | press <buy n|sell id> | close | souls [n] | fill [chest|gold|rune] | cast [fireball|lightning|ice|tornado|necromancy|goldify] | hatch | research [n] | ritual [mana [n] | rate <0-30> | gold | sacrifice [id] | kills [n] | new <tower> | omen <tower> | done <tower> | solo [attack,attack|all] [waves] [speed]]]",
                "Points of Interest: list omens and sites; put an omen on the open Expand buttons (first, or all); make the next " +
                "omen roll succeed; force the exits of the next tile; set the mana per second of the nearest Lightning Trap; open the " +
                "nearest open merchant's shop, buy an offer or sell a treasure there directly, press a button of the open shop " +
                "(confirmations need two presses), close the shop window; send souls into the nearest Soul Urn, or fill it at once " +
                "(with a given reward, else a random one); make the nearest Wizard's Tower cast; hatch the nearest waiting Lizard Nest (during a wave); make the nearest busy Laboratory research n waves now; " +
                "the nearest Blood Ritual: its state, infuse mana at once (all that is left, or n), set its mana per second, offer the gold, " +
                "sacrifice a treasure (by id; without one the window opens), add killing blows (all that are left, or n); " +
                "a completed ritual entombing a tower (ballista, mortar, tesla, frost, flame, poison, shredder, encampment, vampire, " +
                "cannon, monument, obelisk, radar, particle): 'new' expands the nearest open Expand button into one now, 'omen' puts " +
                "the omen on it (expand it yourself), 'done' completes the nearest ritual (or swaps an entombed one's attack); 'solo' plays waves (default 12,15,18) with " +
                "only the entombed ritual fighting, for each attack or one, and counts the monsters that get through.", true, a =>
            {
                string sub = Arg(a, 0, "list").ToLowerInvariant();
                Core.RunState run = TreasureRunMode.Run;
                if (sub == "list")
                {
                    if (run == null) { Print("Not a Treasure Run."); return; }
                    foreach (Core.PoiOmenRecord o in run.PoiOmens) Print($"omen {o.Id} on the Expand button at {o.X},{o.Y} (wave {o.Wave})");
                    foreach (Pois.PoiSite s in Pois.PoiDirector.Sites)
                        Print($"site {s.Def.Id} at {s.Record.X},{s.Record.Y} world {s.Center} exits {(Pois.SectionExits)s.Record.Exits} rot {s.Record.Rotation}: {s.Status}");
                    Print($"{run.PoiOmens.Count} omens, {run.Pois.Count} POIs placed. Defs: " + string.Join(", ", Pois.PoiRegistry.All.Select(d => d.Id)));
                    return;
                }
                if (sub == "omen")
                {
                    Pois.PoiDef def = Pois.PoiRegistry.Find(Arg(a, 1, ""));
                    if (def == null) { Print("Unknown POI."); return; }
                    bool all = Arg(a, 2, "") == "all";
                    int n = 0;
                    foreach (TileSpawnLocation m in FindObjectsOfType<TileSpawnLocation>().OrderBy(m => m.posX).ThenBy(m => m.posY))
                    {
                        if (Pois.PoiDirector.PlaceOmen(m, def)) { n++; Print($"Omen {def.Id} on the Expand button at {m.posX},{m.posY} (world {m.transform.position})."); }
                        if (!all && n > 0) break;
                    }
                    if (n == 0) Print("No open Expand button (or POIs are off).");
                    return;
                }
                if (sub == "next")
                {
                    Pois.PoiDirector.ForceNextOmen = Arg(a, 1, Pois.LightningTrapLogic.Id);
                    Print($"The next new Expand button gets the omen {Pois.PoiDirector.ForceNextOmen}.");
                    return;
                }
                if (sub == "exits")
                {
                    string s = Arg(a, 1, "").ToUpperInvariant();
                    Pois.SectionExits e = Pois.SectionExits.None;
                    if (s.Contains("L")) e |= Pois.SectionExits.Left;
                    if (s.Contains("T")) e |= Pois.SectionExits.Top;
                    if (s.Contains("R")) e |= Pois.SectionExits.Right;
                    Pois.PoiDirector.ForceExits = e == Pois.SectionExits.None ? (Pois.SectionExits?)null : e;
                    Print($"The next tile gets the exits {e} (if a fitting vanilla tile exists).");
                    return;
                }
                if (sub == "rate")
                {
                    Pois.LightningTrap trap = FindObjectsOfType<Pois.LightningTrap>().OrderBy(t => t.Center.sqrMagnitude).FirstOrDefault();
                    if (trap == null) { Print("No Lightning Trap."); return; }
                    trap.SetRate(int.Parse(Arg(a, 1, "15")));
                    Print($"Lightning Trap at {trap.Center}: {trap.Status}");
                    return;
                }
                if (sub == "shop" || sub == "buy" || sub == "sell")
                {
                    Pois.Merchant m = FindObjectsOfType<Pois.Merchant>().Where(x => !x.Closed).OrderBy(x => x.Center.sqrMagnitude).FirstOrDefault();
                    if (m == null) { Print("No open merchant."); return; }
                    if (sub == "shop") Pois.MerchantShopUI.Open(m);
                    else if (sub == "buy") Print(m.Buy(int.Parse(Arg(a, 1, "0"))) ? "Bought." : "Can't buy that.");
                    else
                    {
                        Treasures.TreasureDef d = Treasures.TreasureRegistry.Get(Arg(a, 1, ""));
                        Print(d == null ? "Unknown treasure." : m.Sell(d) ? "Sold." : $"Can't sell: {Treasures.TreasureSale.WhyNot(d) ?? "not owned"}");
                    }
                    Print($"{m.Def.Name} at {m.Center}: {m.Status}");
                    return;
                }
                if (sub == "press")
                {
                    Print(Pois.MerchantShopUI.Press(Rest(a, 1)) ? "Pressed." : "No shop open (or unknown button).");
                    return;
                }
                if (sub == "close")
                {
                    Pois.MerchantShopUI.Close();
                    return;
                }
                if (sub == "souls" || sub == "fill")
                {
                    Pois.SoulUrn urn = FindObjectsOfType<Pois.SoulUrn>().Where(u => !u.Full && !u.Bursting).OrderBy(u => u.Center.sqrMagnitude).FirstOrDefault();
                    if (urn == null) { Print("No charging Soul Urn."); return; }
                    if (sub == "souls") Print($"Sent {urn.AddSouls(int.Parse(Arg(a, 1, "10")))} souls.");
                    else
                    {
                        string r = Arg(a, 1, "").ToLowerInvariant();
                        urn.ForceFill(r == "chest" ? Pois.UrnReward.Chest : r == "gold" ? Pois.UrnReward.Gold : r == "rune" ? Pois.UrnReward.Rune : (Pois.UrnReward?)null);
                        Print("Filling.");
                    }
                    Print($"Soul Urn: {urn.Status}");
                    return;
                }
                if (sub == "cast")
                {
                    Pois.WizardTower w = Pois.WizardTower.All.Where(x => x != null).OrderBy(x => x.Center.sqrMagnitude).FirstOrDefault();
                    if (w == null) { Print("No Wizard's Tower."); return; }
                    string s = Arg(a, 1, "").ToLowerInvariant();
                    Pois.WizardSpell? spell = null;
                    foreach (Pois.WizardSpell x in Pois.WizardTowerLogic.Spells)
                        if (s.Length > 0 && Pois.WizardTowerLogic.Name(x).ToLowerInvariant().Replace(" ", "").StartsWith(s)) { spell = x; break; }
                    w.Forced = spell;
                    Print(w.TryCast() ? $"Cast{(spell != null ? " " + Pois.WizardTowerLogic.Name(spell.Value) : "")}." : "No monster in range (forced for the next cast).");
                    Print($"Wizard's Tower: {w.Status}");
                    return;
                }
                if (sub == "hatch")
                {
                    Pois.LizardNest n = FindObjectsOfType<Pois.LizardNest>().Where(x => x.State == Pois.LizardNest.NestState.Waiting).OrderBy(x => x.Center.sqrMagnitude).FirstOrDefault();
                    if (n == null) { Print("No waiting Lizard Nest."); return; }
                    if (SpawnManager.instance == null || !SpawnManager.instance.combat) { Print("Only during a wave (start one first)."); return; }
                    n.ForceHatch();
                    Print($"Lizard Nest: {n.Status}");
                    return;
                }
                if (sub == "research")
                {
                    Pois.Laboratory l = Pois.Laboratory.All.Where(x => x != null && !x.Empty).OrderBy(x => x.Center.sqrMagnitude).FirstOrDefault();
                    if (l == null) { Print("No Laboratory with something in its chamber."); return; }
                    int n = int.Parse(Arg(a, 1, "1"));
                    for (int i = 0; i < n; i++) l.ForceResearch();
                    Print($"Laboratory: {l.Status}. Research: {Pois.LabResearch.Summary()}");
                    return;
                }
                if (sub == "ritual")
                {
                    string what = Arg(a, 1, "").ToLowerInvariant();
                    if (what == "new" || what == "omen")
                    {
                        bool bare = Arg(a, 2, "") == "none";
                        var (prefab, type) = RitualTower(Arg(a, 2, "ballista"));
                        if (prefab == null && !bare) { Print($"No attacking tower matches '{Arg(a, 2, "")}'."); return; }
                        Pois.PoiDef def = Pois.PoiRegistry.Find(Pois.BloodRitualLogic.Id);
                        TileSpawnLocation marker = FindObjectsOfType<TileSpawnLocation>().Where(m => m.gameObject.activeInHierarchy)
                            .OrderBy(m => m.transform.position.sqrMagnitude).FirstOrDefault(m => Pois.PoiDirector.PlaceOmen(m, def));
                        if (marker == null) { Print("No open Expand button (or POIs are off)."); return; }
                        Pois.BloodRitual.DevOnPlaced = bare ? (System.Action<Pois.BloodRitual>)null : r => r.StartCoroutine(CompleteRitual(r, prefab, type));
                        Print($"Blood Ritual omen on the Expand button at {marker.posX},{marker.posY}: it comes complete, entombing a {type}.");
                        if (what == "new") marker.SpawnTile();
                        return;
                    }
                    Pois.BloodRitual r = Pois.BloodRitual.All.Where(x => x != null).OrderBy(x => x.Center.sqrMagnitude).FirstOrDefault();
                    if (r == null) { Print("No Blood Ritual."); return; }
                    if (what == "open") { r.DevOpenPopup(); Print("Popup opened."); return; }
                    if (what == "solo")
                    {
                        if (!r.Complete) { Print("The nearest Blood Ritual isn't complete (poi ritual new <tower>)."); return; }
                        string which = Arg(a, 2, "all").ToLowerInvariant();
                        string[] names = which.Split(',');
                        var attacks = Pois.BloodRitualLogic.Defs.Where(d => which == "all" || names.Any(n => d.Attack.ToString().ToLowerInvariant().Contains(n)
                                                                           || d.Name.ToLowerInvariant().Contains(n))).Select(d => d.Attack).ToList();
                        if (attacks.Count == 0) { Print($"No attack matches '{which}'."); return; }
                        int[] waves = Arg(a, 3, "12,15,18").Split(',').Select(int.Parse).ToArray();
                        float speed = float.Parse(Arg(a, 4, "3"), System.Globalization.CultureInfo.InvariantCulture);
                        r.StartCoroutine(Debugging.BloodSolo.Run(r, attacks, waves, speed));
                        return;
                    }
                    if (what == "done")
                    {
                        var (prefab, type) = RitualTower(Arg(a, 2, "ballista"));
                        if (prefab == null) { Print($"No attacking tower matches '{Arg(a, 2, "")}'."); return; }
                        if (r.Complete) Print(r.DevRetomb(type) ? $"Blood Ritual now attacks as an entombed {type}." : "Can't.");
                        else r.StartCoroutine(CompleteRitual(r, prefab, type));
                        return;
                    }
                    switch (what)
                    {
                        case "mana": r.DevInfuse(int.Parse(Arg(a, 2, Pois.BloodRitualLogic.ManaNeeded.ToString()))); break;
                        case "rate": r.SetRate(int.Parse(Arg(a, 2, "10"))); break;
                        case "gold": r.OfferGold(); break;
                        case "sacrifice":
                        {
                            string id = Arg(a, 2, "");
                            if (id.Length == 0) { Pois.SacrificeUI.Open(r); break; }
                            TreasureDef def = FindTreasure(id);
                            Print(def != null && r.Sacrifice(def) ? $"Sacrificed {def.Name}." : $"Can't sacrifice '{id}'{(def != null ? ": " + (Pois.BloodRitual.WhyNot(def) ?? "not owned or not this rite") : "")}.");
                            break;
                        }
                        case "kills": r.DevKills(int.Parse(Arg(a, 2, Pois.BloodRitualLogic.KillsNeeded.ToString()))); break;
                    }
                    Print($"Blood Ritual: {r.Status}");
                    return;
                }
                Print("Unknown subcommand.");
            });

            Add("cells", "cells <x> <z> [step=1]", "Height map of the 7x7 tile around a cell: first hit layer (G grass, P path, B building, - other) and height in thirds.", false, a =>
            {
                int cx = int.Parse(Arg(a, 0, "0")), cz = int.Parse(Arg(a, 1, "0"));
                float step = float.Parse(Arg(a, 2, "1"), System.Globalization.CultureInfo.InvariantCulture);
                int n = Mathf.RoundToInt(3f / step);
                for (int iz = n; iz >= -n; iz--)
                {
                    var sb = new StringBuilder();
                    for (int ix = -n; ix <= n; ix++)
                    {
                        var p = new Vector3(cx + ix * step, 40f, cz + iz * step);
                        if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) { sb.Append("  .   "); continue; }
                        string l = LayerMask.LayerToName(hit.collider.gameObject.layer);
                        char c = l == "Grass" ? 'G' : l == "Path" ? 'P' : l == "Building" ? 'B' : '-';
                        sb.Append($"{c}{hit.point.y * 3f,5:0.00}");
                    }
                    Print(sb.ToString());
                }
            });

            Add("shaders", "shaders [filter]", "Lists loaded shaders (what materials can use at runtime).", false, a =>
            {
                string f = Rest(a, 0);
                foreach (string s in Resources.FindObjectsOfTypeAll<Shader>().Select(s => s.name).Where(n => Matches(n, f)).Distinct().OrderBy(n => n))
                    Print(s);
            });

            Add("colliders", "colliders <objectName>", "Lists colliders on and under an object (bounds, layer, trigger).", false, a =>
            {
                string q = Rest(a, 0);
                GameObject go = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.activeInHierarchy && g.name == q)
                                ?? Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.activeInHierarchy && Matches(g.name, q));
                if (go == null) { Print("Not found."); return; }
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                    Print($"{PathOf(c.transform)}  {c.GetType().Name}  bounds {c.bounds.min} - {c.bounds.max}  layer {LayerMask.LayerToName(c.gameObject.layer)}  trigger {c.isTrigger}  enabled {c.enabled}");
                Print($"UIManager clickable: {MaskNames(UIManager.instance != null ? UIManager.instance.clickableMask.value : 0)}");
                Print($"Buildable mask: {MaskNames(BuildingManager.instance != null ? BuildingManager.instance.buildableMask.value : 0)}");
            });

            Add("active", "active <objectName> <0|1>", "Shows/hides a scene object (e.g. UniverseLibCanvas for clean screenshots).", false, a =>
            {
                string name = Arg(a, 0, "");
                bool on = Arg(a, 1, "1") != "0";
                GameObject go = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.name == name)
                                ?? Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && Matches(g.name, name));
                if (go == null) { Print("Not found."); return; }
                go.SetActive(on);
                Print($"{PathOf(go.transform)} {(on ? "shown" : "hidden")}.");
            });

            Add("towerui", "towerui <x> <z>", "Opens the popup of the tower or building nearest to a grid cell (like a click).", true, a =>
            {
                var at = new Vector3(float.Parse(Arg(a, 0, "0")), 0f, float.Parse(Arg(a, 1, "0")));
                MonoBehaviour target = FindObjectsOfType<MonoBehaviour>().Where(m => m is IBuildable)
                    .OrderBy(m => Vector3.SqrMagnitude(new Vector3(m.transform.position.x, 0f, m.transform.position.z) - at)).FirstOrDefault();
                if (target == null) { Print("No tower or building."); return; }
                ((IBuildable)target).SpawnUI();
                Print($"Opened {target.name} at {target.transform.position}.");
            });

            Add("click", "click", "Clicks the castle (opens its info popup like a mouse click).", true, a =>
            {
                CastleInfo.Show();
                Print("Castle popup opened.");
            });

            Add("flash", "flash", "Arcane Spire: plays the obliteration flash.", true, a =>
            {
                (CastleRuntime.Behaviour as ArcaneSpireBehaviour)?.DebugFlash();
                Print("Flash.");
            });

            Add("uitree", "uitree <objectName> [depth=3]", "Dumps a UI hierarchy: rect size, position, scale, layout components and text sizes.", false, a =>
            {
                string q = Arg(a, 0, "");
                int depth = int.Parse(Arg(a, 1, "3"));
                Transform root = Resources.FindObjectsOfTypeAll<RectTransform>()
                    .FirstOrDefault(t => t.gameObject.scene.IsValid() && t.name == q)?.transform;
                if (root == null) { Print($"No UI object named '{q}'."); return; }
                var chain = new List<string>();
                for (Transform p = root.parent; p != null; p = p.parent) chain.Add(p.name);
                if (chain.Count > 0) Print("parents: " + string.Join(" < ", chain));
                void Dump(Transform t, int level)
                {
                    var rt = t as RectTransform;
                    var parts = new List<string>();
                    if (rt != null) parts.Add($"size {rt.rect.width:0}x{rt.rect.height:0} pos {rt.anchoredPosition.x:0},{rt.anchoredPosition.y:0} scale {rt.localScale.x:0.##}");
                    foreach (Component c in t.GetComponents<Component>())
                    {
                        if (c is UnityEngine.UI.LayoutGroup lg) parts.Add(lg.GetType().Name + (lg is UnityEngine.UI.HorizontalOrVerticalLayoutGroup h ? $"(spacing {h.spacing:0})" : ""));
                        else if (c is UnityEngine.UI.Text tx) parts.Add($"Text {tx.fontSize}{(tx.resizeTextForBestFit ? $" fit {tx.resizeTextMinSize}-{tx.resizeTextMaxSize}" : "")}");
                        else if (c is UnityEngine.UI.LayoutElement || c is UnityEngine.UI.ContentSizeFitter || c is Canvas || c is UnityEngine.UI.CanvasScaler) parts.Add(c.GetType().Name);
                    }
                    Print($"{new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")}: {string.Join(", ", parts)}");
                    if (level < depth) foreach (Transform child in t) Dump(child, level + 1);
                }
                Dump(root, 0);
            });

            Add("bounds", "bounds <objectName>", "Renderer bounds of matching active objects (to check overlaps).", false, a =>
            {
                string q = Rest(a, 0);
                int n = 0;
                foreach (Renderer r in Resources.FindObjectsOfTypeAll<Renderer>())
                {
                    if (!r.gameObject.scene.IsValid() || !r.gameObject.activeInHierarchy || !Matches(PathOf(r.transform), q)) continue;
                    Print($"{PathOf(r.transform)}  min {r.bounds.min}  max {r.bounds.max}");
                    if (++n >= 40) { Print("..."); break; }
                }
            });

            Add("treasuredoc", "treasuredoc", "Writes the treasure list to console/treasures.md (docs) and console/treasures.jsonl (the catalog for run databases).", false, a =>
            {
                var sb = new StringBuilder();
                sb.AppendLine("# Treasures").AppendLine();
                sb.AppendLine("Generated from the source (`src/TreasureRun/Treasures/Effects`, console command `treasuredoc`, which also writes the " +
                              "catalog `treasures.jsonl`). Treasures in the `Starter` and `Placeholder` modules are placeholders for the first " +
                              "recorded runs, not the intended design. Castle treasures only appear with their castle.").AppendLine();
                foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
                {
                    var list = TreasureRegistry.All.Where(d => d.Rarity == r).OrderBy(d => d.Castle ?? "").ThenBy(d => d.Name).ToList();
                    if (list.Count == 0) continue;
                    sb.AppendLine().AppendLine($"## {r}").AppendLine();
                    sb.AppendLine("| Treasure | Effect | Module |").AppendLine("|---|---|---|");
                    foreach (TreasureDef d in list)
                    {
                        string module = d.Castle != null ? $"Castle ({CastleRegistry.Get(d.Castle)?.Name ?? d.Castle})" : d.Module;
                        sb.AppendLine($"| **{d.Name}** (`{d.Id}`) | {d.Description.Replace("|", "/")} | {module} |");
                    }
                }
                sb.AppendLine().AppendLine($"Total: {TreasureRegistry.All.Count}");
                string file = System.IO.Path.Combine(Dir, "treasures.md");
                File.WriteAllText(file, sb.ToString());
                Print($"Wrote {file}");

                // The catalog: one JSON object per treasure, for joining recorded runs (docs/run-recording.md).
                var lines = TreasureRegistry.All.OrderBy(d => d.Rarity).ThenBy(d => d.Id).Select(d => new Recording.Json()
                    .Str("id", d.Id).Str("name", d.Name).Str("rarity", d.Rarity.ToString()).Num("rarityRank", (int)d.Rarity)
                    .Str("module", d.Module).Str("castle", d.Castle).Str("exclusionGroup", d.ExclusionGroup)
                    .Bool("unique", d.Unique).Num("weight", d.Weight).Strs("tags", d.Tags).Str("description", d.Description)
                    .Str("mod", Plugin.Version).Line());
                string catalog = System.IO.Path.Combine(Dir, "treasures.jsonl");
                File.WriteAllLines(catalog, lines);
                Print($"Wrote {catalog}");
            });

            Add("balance", "balance <id|title> | report | coverage | pathstats",
                "Balance points (docs/balance-framework.md): one item's points and curve, the full report (console/balance.md, .csv), " +
                "items without a spec, or the map's path statistics.", false, a => Print(Balance.Game.BalanceGame.Command(a, Dir)));

            Add("zoom", "zoom <size> [x z]", "Orthographic camera size (vanilla 1-50) and optional focus point.", false, a =>
            {
                if (Camera.main != null) Camera.main.orthographicSize = float.Parse(Arg(a, 0, "10"), System.Globalization.CultureInfo.InvariantCulture);
                if (a.Length >= 3 && CameraController.instance != null)
                    CameraController.instance.transform.position = new Vector3(
                        float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), 0f,
                        float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture));
                Print("Camera set.");
            });

            Add("closeui", "closeui", "Closes the open building/tower popup.", true, a =>
            {
                if (UIManager.instance != null && UIManager.instance.currentUI != null) UIManager.instance.CloseUI(UIManager.instance.currentUI);
                Pois.MerchantShopUI.Close();
                Print("Closed.");
            });

            Add("ghost", "ghost", "Necropolis: raises a ghost from the enemy farthest from the castle (without killing it).", true, a =>
            {
                var owner = CastleRuntime.Behaviour as NecropolisBehaviour;
                Enemy e = SpawnManager.instance.currentEnemies.Where(x => x != null && x.pathfinder != null)
                    .OrderByDescending(x => x.pathfinder.distanceFromEnd).FirstOrDefault(); // farthest: in the open, easy to see
                if (owner == null || e == null) { Print("Needs the Necropolis and an enemy."); return; }
                Print(RisenMinion.Raise(e, 50, owner) != null ? "Ghost raised." : "Failed.");
            });

            Add("siegeaim", "siegeaim", "Siege Workshop: prints the cannon's current ballistic solution.", true, a =>
            {
                var tower = UnityEngine.Object.FindObjectOfType<SiegeCastleTower>()?.Tower;
                Enemy e = tower != null && tower.currentTarget != null ? tower.currentTarget.GetComponent<Enemy>() : null;
                if (e == null) { Print("No target."); return; }
                Vector3 from = tower.muzzle.position;
                Ballistics.Solve(from, e.transform.position, out Vector3 v0, out float t0);
                Ballistics.SolveLeading(from, e, out Vector3 v1, out Vector3 aim);
                float pitch(Vector3 v) => Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
                Print($"muzzle {from} target {e.transform.position} aim {aim}\nno lead: pitch {pitch(v0):0} speed {v0.magnitude:0.0} t {t0:0.00}\nlead: pitch {pitch(v1):0} speed {v1.magnitude:0.0}");
            });

            Add("planes", "planes", "Lists Radar planes: ascension, position, target, bomber/blimp state.", true, a =>
            {
                foreach (BiPlane p in UnityEngine.Object.FindObjectsOfType<BiPlane>())
                {
                    var asc = p.GetComponent<Ascensions.AscendedPlane>();
                    string extra = asc is Ascensions.CarpetBomber b ? $" bombs {b.Bombs} phase {b.PhaseName}"
                                 : asc is Ascensions.WarBlimp w ? " " + w.Status : "";
                    Print($"{(asc != null ? asc.GetType().Name : "BiPlane")} at {p.transform.position} target {(p.target != null ? p.target.name : "-")} " +
                          $"owner {(asc?.Owner != null ? asc.Owner.transform.position.ToString() : "?")} rps {p.rps:0.000} speed {p.speed:0.0}{extra}");
                }
            });

            Add("deckbuild", "deckbuild <name>", "War Blimp: builds a tower on the first free blimp deck (free).", true, a =>
            {
                var prefabs = BuildPrefabs();
                string q = Arg(a, 0, "");
                var match = prefabs.FirstOrDefault(p => string.Equals(p.Key, q, StringComparison.OrdinalIgnoreCase));
                if (match.Value.Key == null) match = prefabs.FirstOrDefault(p => Matches(p.Key, q));
                if (match.Value.Key == null) { Print($"No building matches '{q}'."); return; }
                var deck = Ascensions.BlimpDeck.All.FirstOrDefault(d => d.IsFree);
                if (deck == null) { Print("No free blimp deck."); return; }
                if (!Ascensions.BlimpDeck.CanCarry(match.Value.Key)) { Print($"{match.Key} cannot go on a deck."); return; }
                GameObject go = deck.Build(match.Value.Key);
                Tower t = go.GetComponent<Tower>();
                Print($"Built {match.Key} on the blimp deck at {go.transform.position} (damage {t?.damage}, range {t?.range:0.0}).");
            });

            Add("castleinfo", "castleinfo", "Opens the castle info panel (same as clicking the castle).", true, a =>
            {
                CastleInfo.Show();
                Print(CastleInfo.BuildText());
            });
        }

        private static bool Matches(string text, string query) =>
            !string.IsNullOrEmpty(text) && (query.Length == 0 || text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);

        private static TreasureDef FindTreasure(string q) =>
            TreasureRegistry.Get(q)
            ?? TreasureRegistry.All.FirstOrDefault(d => string.Equals(d.Name, q, StringComparison.OrdinalIgnoreCase))
            ?? TreasureRegistry.All.FirstOrDefault(d => Matches(d.Id, q) || Matches(d.Name, q));

        /// <summary>
        /// Places a building from the build buttons (name or part of it) at a grid cell like the build menu would.
        /// Returns null (with the reason in <paramref name="message"/>) if the cell is not free grass.
        /// </summary>
        internal static GameObject BuildAt(string name, int x, int z, bool pay, out string message)
        {
            var prefabs = BuildPrefabs();
            var match = prefabs.FirstOrDefault(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase));
            if (match.Value.Key == null) match = prefabs.FirstOrDefault(p => Matches(p.Key, name));
            if (match.Value.Key == null) { message = $"No building matches '{name}'. See 'buildings'."; return null; }
            if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 80f, BuildingManager.instance.buildableMask, QueryTriggerInteraction.Ignore))
            { message = "Nothing below that cell."; return null; }
            if (hit.collider.gameObject.layer != LayerMask.NameToLayer("Grass"))
            { message = $"Cell blocked by {hit.collider.name} (layer {LayerMask.LayerToName(hit.collider.gameObject.layer)})."; return null; }
            Vector3 pos = new Vector3(x, Mathf.Round(3f * hit.point.y) / 3f, z);
            if (Pois.WizardLand.Refuses(pos, match.Value.Key)) { message = Pois.WizardLand.Refusal + "."; return null; }
            int price = match.Value.Value.currentPrice;
            Pois.Laboratory lab = Pois.Laboratory.SlotAt(pos);
            GameObject go = lab != null && lab.Empty ? lab.Insert(match.Value.Key, pay ? price : 0) : null;
            if (go == null)
            {
                go = UnityEngine.Object.Instantiate(match.Value.Key, pos, Quaternion.identity);
                go.GetComponent<IBuildable>()?.SetStats();
            }
            if (pay) ResourceManager.instance.Spend(price);
            message = $"Built {match.Key} at {x},{z} (height +{Mathf.RoundToInt(pos.y * 3f) - 1}){(Pois.LabSpecimen.Is(go) ? " in a Laboratory's chamber" : "")}.";
            return go;
        }

        /// <summary>The build prefab name and tower type of an attacking tower by any part of its name or type (not the Lookout).</summary>
        private static (string prefab, TowerType type) RitualTower(string query)
        {
            string q = query.ToLowerInvariant();
            if (q == "ballista") q = "crossbow";
            if (q == "mortar") q = "morter";
            if (q == "vampire" || q == "lair") q = "vampire";
            var towers = new List<(string prefab, TowerType type)>();
            foreach (var p in BuildPrefabs())
            {
                Tower t = p.Value.Key.GetComponent<Tower>();
                if (t == null || t.towerType == TowerType.Lookout) continue;
                if (!Enum.TryParse(t.towerType.ToString(), out Balance.TowerKind kind) || Pois.BloodRitualLogic.AttackOf(kind) == null) continue;
                towers.Add((p.Key, t.towerType));
            }
            // The exact type first ("cannon" is the Cannon, not the Particle Cannon), then any part of a name.
            foreach (var t in towers) if (string.Equals(t.type.ToString(), q, StringComparison.OrdinalIgnoreCase)) return t;
            foreach (var t in towers) if (t.type.ToString().StartsWith(q, StringComparison.OrdinalIgnoreCase)) return t;
            foreach (var t in towers) if (Matches(t.prefab, q) || Matches(t.type.ToString(), q)) return t;
            return (null, TowerType.Crossbow);
        }

        /// <summary>
        /// Completes a Blood Ritual for testing: the first three rites at once, the tower built free in its centre, the
        /// kills added; the ritual then entombs it as in play.
        /// </summary>
        private static System.Collections.IEnumerator CompleteRitual(Pois.BloodRitual r, string prefab, TowerType type)
        {
            yield return null;
            if (r == null) yield break;
            r.DevRites();
            yield return null;
            Vector2Int g = r.Grid;
            GameObject built = BuildAt(prefab, g.x, g.y, false, out string message);
            Print(message);
            if (built == null) yield break;
            yield return new WaitForSeconds(0.1f);
            r.DevScan();
            r.DevKills(Pois.BloodRitualLogic.KillsNeeded);
            Print($"Blood Ritual at {g.x},{g.y}: entombing the {type}.");
        }

        /// <summary>Build button prefab per name (key = prefab name), with its flyweight for the price.</summary>
        internal static List<KeyValuePair<string, KeyValuePair<GameObject, TowerFlyweight>>> BuildPrefabs()
        {
            return Resources.FindObjectsOfTypeAll<BuildButtonUI>()
                .Where(b => b.gameObject.scene.IsValid() && b.tower != null)
                .GroupBy(b => b.tower.name)
                .Select(g => new KeyValuePair<string, KeyValuePair<GameObject, TowerFlyweight>>(
                    g.Key, new KeyValuePair<GameObject, TowerFlyweight>(g.First().tower, g.First().towerFlyweight)))
                .OrderBy(p => p.Key)
                .ToList();
        }

        private static string MaskNames(int mask) =>
            string.Join(", ", Enumerable.Range(0, 32).Where(i => (mask & (1 << i)) != 0).Select(i => $"{i}:{LayerMask.LayerToName(i)}"));

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        private static string StateText()
        {
            var sb = new StringBuilder();
            sb.Append($"scene {SceneManager.GetActiveScene().name}, time scale {Time.timeScale}");
            if (GameManager.instance != null && ResourceManager.instance != null && SpawnManager.instance != null)
            {
                GameManager gm = GameManager.instance;
                ResourceManager rm = ResourceManager.instance;
                SpawnManager sm = SpawnManager.instance;
                sb.Append($"\ncastle {CastleRuntime.Active?.Name ?? "?"}, {(TreasureRunMode.Active ? "Treasure Run" : "normal")}, lanes {gm.gameMode}");
                sb.Append($"\nlevel {sm.level}, combat {sm.combat}, enemies {sm.currentEnemies.Count}, game over {gm.gameOver}");
                sb.Append($"\nhealth {gm.health / 10}/{gm.maxHealth / 10}, gold {rm.gold}, mana {rm.mana}/{rm.maxMana}");
                sb.Append($"\ncards in pool {CardManager.instance?.availableCards.Count}, drawing {CardManager.instance?.drawingCards}, offer open {TreasureOfferUI.IsShowing}");
                if (TreasureRunMode.Active) sb.Append($"\ntreasures {TreasureInventory.TotalOwned}: {string.Join(", ", TreasureRunMode.Run.OwnedTreasures)}");
                string info = CastleRuntime.Behaviour?.InfoText();
                if (!string.IsNullOrEmpty(info)) sb.Append("\n" + info);
            }
            return sb.ToString();
        }
    }
}
