using BepInEx.Configuration;

namespace TreasureRun.Core
{
    /// <summary>BepInEx config entries (editable in-game via ConfigurationManager, F1).</summary>
    internal static class ModConfig
    {
        public static ConfigEntry<bool> ShowDevHud { get; private set; }
        public static ConfigEntry<bool> DebugTools { get; private set; }
        public static ConfigEntry<bool> DebugBalanceOverlay { get; private set; }
        public static ConfigEntry<UnityEngine.KeyCode> DebugLevelUpKey { get; private set; }
        public static ConfigEntry<UnityEngine.KeyCode> DebugOfferKey { get; private set; }
        public static ConfigEntry<UnityEngine.KeyCode> DebugGrantWindowKey { get; private set; }
        public static ConfigEntry<float> DebugMythicalWeight { get; private set; }
        public static ConfigEntry<int> DebugAutoStartGameMode { get; private set; }
        public static ConfigEntry<bool> DebugAutoOpenPlayMenu { get; private set; }
        public static ConfigEntry<bool> DebugScreenshotTour { get; private set; }
        public static ConfigEntry<string> DebugAutoStartCastle { get; private set; }
        public static ConfigEntry<UnityEngine.KeyCode> DebugModelKey { get; private set; }
        public static ConfigEntry<string> DebugPreviewModels { get; private set; }
        public static ConfigEntry<bool> LoadingAnimation { get; private set; }
        public static ConfigEntry<bool> DragToBuild { get; private set; }
        public static ConfigEntry<bool> SpeedButton { get; private set; }
        public static ConfigEntry<bool> ResponsiveTargeting { get; private set; }
        public static ConfigEntry<UnityEngine.KeyCode> SpeedKey { get; private set; }
        public static ConfigEntry<int> HwachaRockets { get; private set; }
        public static ConfigEntry<bool> PoiEnabled { get; private set; }
        public static ConfigEntry<float> PoiOmenChance { get; private set; }
        public static ConfigEntry<bool> DebugPoiForce { get; private set; }
        public static ConfigEntry<bool> CustomWaves { get; private set; }
        public static ConfigEntry<bool> WavePreview { get; private set; }
        public static ConfigEntry<bool> RecordingEnabled { get; private set; }

        /// <summary>The plugin's config file (for the dev console's <c>config</c> command).</summary>
        public static ConfigFile File { get; private set; }

        public static void Bind(ConfigFile config)
        {
            File = config;
            LoadingAnimation = config.Bind("General", "LoadingAnimation", true,
                "Play the circle wipe when switching between menu and game. Off: the loading screen appears and disappears " +
                "instantly. (The vanilla 3-second minimum loading time is always removed.) Also in the in-game Options menu.");
            DragToBuild = config.Bind("General", "DragToBuild", true,
                "In build mode, hold Shift and keep the left mouse button pressed after placing a tower to paint a line of " +
                "the same tower or building over every free cell the cursor passes (one per cell, each at its usual price). " +
                "Also in the in-game Options menu.");
            SpeedButton = config.Bind("General", "SpeedButton", true,
                "Show the game speed button (1x, 2x, 5x) at the bottom right of the game screen, in every mode.");
            ResponsiveTargeting = config.Bind("General", "ResponsiveTargeting", true,
                "Towers see a monster entering their range the same physics step (vanilla: every 0.25-1 s), drop a target that " +
                "died or left their range at once, rank their targets anew every 0.2 s and start each wave ready to fire. " +
                "Uses one shared grid of the monsters instead of a physics query per tower. In every mode.");
            SpeedKey = config.Bind("General", "SpeedKey", UnityEngine.KeyCode.F,
                "Key that cycles the game speed (1x, 2x, 5x), like the speed button.");
            HwachaRockets = config.Bind("Ascensions", "HwachaRockets", 20,
                "Rockets per Hwacha volley (Cannon ascension). The damage per rocket stays the same, so more rockets = more damage.");
            PoiEnabled = config.Bind("PointsOfInterest", "Enabled", true,
                "Treasure Run: Points of Interest. After each expansion, every new Expand button may get an omen: the icon of " +
                "the POI that the button will place (docs/poi-plan.md).");
            // A new key, so the old default (10%) left in existing config files doesn't stay.
            PoiOmenChance = config.Bind("PointsOfInterest", "OmenChancePerButton", (float)Pois.PoiOddsLogic.OmenChance,
                "Chance (0-1) that a new Expand button gets an omen. Rolled through luck (category POI). About 37 buttons a run " +
                "become a section, so the default 4% gives about 1.5 POIs in a run to wave 45.");
            CustomWaves = config.Bind("Waves", "Custom", true,
                "Treasure Run: play the authored waves (docs/custom-waves-plan.md) instead of vanilla's random ones: fixed " +
                "groups, named key rounds, the same waves in every lane mode. Off: vanilla waves. Endless (after wave 45) plays " +
                "vanilla's generated waves, made tougher to match.");
            WavePreview = config.Bind("Waves", "Preview", true,
                "Treasure Run: show the next wave (its groups, a key round's name and warning) between waves. A development aid " +
                "for now: like BTD6's rounds, the waves are meant to be learned, so it goes before release.");
            RecordingEnabled = config.Bind("Recording", "Enabled", false,
                "Records every game (normal and Treasure Run) to plugins/TreasureRun/recordings as JSON Lines: settings, board " +
                "snapshots at each wave start, wave outcomes and picks. For balancing; no personal data (docs/run-recording.md).");
            DebugPoiForce = config.Bind("Debug", "PoiForce", false,
                "Development: every new Expand button gets an omen (when a POI is available at the current wave).");
            ShowDevHud = config.Bind("Debug", "ShowDevHud", true,
                "Show a small overlay with Treasure Run state while a run is active.");
            DebugTools = config.Bind("Debug", "DebugTools", true,
                "Enable debug hotkeys during a Treasure Run.");
            DebugBalanceOverlay = config.Bind("Debug", "BalanceOverlay", false,
                "Development (with DebugTools): show each offered card's and treasure's balance points (docs/balance-framework.md).");
            DebugLevelUpKey = config.Bind("Debug", "LevelUpDrawKey", UnityEngine.KeyCode.F7,
                "Hotkey: show a level-up card draw right now (normal cards, slots can roll treasures).");
            DebugOfferKey = config.Bind("Debug", "OfferTreasureKey", UnityEngine.KeyCode.F8,
                "Hotkey: show a treasure offer (pick 1 of 3) right now.");
            DebugGrantWindowKey = config.Bind("Debug", "GrantWindowKey", UnityEngine.KeyCode.F9,
                "Hotkey: open a window listing all treasures; click one to gain it.");
            DebugAutoStartGameMode = config.Bind("Debug", "AutoStartGameMode", 0,
                "Development: 1-4 = load straight into a Treasure Run with that many lanes when the main menu appears (once per launch). 0 = off.");
            DebugAutoOpenPlayMenu = config.Bind("Debug", "AutoOpenPlayMenu", false,
                "Development: open the play menu automatically when the main menu appears.");
            DebugScreenshotTour = config.Bind("Debug", "ScreenshotTour", false,
                "Development: with AutoOpenPlayMenu, select every castle and save a screenshot of each to plugins/TreasureRun/screens.");
            DebugAutoStartCastle = config.Bind("Debug", "AutoStartCastle", "",
                "Development: castle id used by AutoStartGameMode (empty = current selection). With ScreenshotTour, the run starts " +
                "a wave and saves screenshots of the game scene.");
            DebugModelKey = config.Bind("Debug", "ReloadModelsKey", UnityEngine.KeyCode.F6,
                "Hotkey: reload all .vox models from disk, re-apply model overrides and spawn the preview models next to the castle.");
            DebugPreviewModels = config.Bind("Debug", "PreviewModels", "examples/castle",
                "Comma-separated model names (path inside the models folder, without .vox) spawned next to the castle by the reload hotkey.");
            DebugMythicalWeight = config.Bind("Debug", "MythicalWeight", 0f,
                "Draft weight of Mythical treasures (normal play: 0, they never roll). Other rarities weigh roughly 1-55.");
        }
    }
}
