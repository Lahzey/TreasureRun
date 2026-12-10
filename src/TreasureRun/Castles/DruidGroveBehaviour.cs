using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Cards;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.Castles
{
    /// <summary>
    /// Druid Grove: 20 health. Trees grow far more often on new tiles, a few grow around the grove at the start and new
    /// ones sprout on free cells after every wave, more likely the closer a cell is to the grove. Every tree pays only a
    /// third of the vanilla chop gold, but chopping heals the castle, and towers next to a tree or the grove attack 20%
    /// faster (green leaves drift round them): each chop trades a tower's speed for gold and health. Numbers and rules in
    /// <see cref="DruidGroveLogic"/>. Houses, graves and iron veins never appear (content that needs them is banned).
    /// </summary>
    [HarmonyPatch]
    internal sealed class DruidGroveBehaviour : CastleBehaviour
    {
        public const int StartingTrees = 6;
        public const int BaseHealPerChop = 1;
        // Castle cards and treasures
        public const int HealPerHeartwood = 1;
        public const int SaplingSeedsTrees = 4;
        public const int IronbarkPerChop = 2;
        public const int IronbarkCap = 24;
        public const int GoldenSapHeal = 2;

        private int treesGrown;
        private int ironbarkGained;

        public static int HealPerChop =>
            BaseHealPerChop + HealPerHeartwood * Cards.CardCounters.Get(CastleCards.Heartwood)
            + (Treasures.TreasureInventory.Owns(CastleTreasures.GoldenSap) ? GoldenSapHeal : 0);

        public static float RegrowthPerWave(int level) =>
            DruidGroveLogic.Regrowth(level, Treasures.TreasureInventory.Owns(CastleTreasures.SaplingSeeds) ? SaplingSeedsTrees : 0);

        private static float TreeGoldFactor => DruidGroveLogic.TreeGold * (Treasures.TreasureInventory.Owns(CastleTreasures.GoldenSap) ? 2f : 1f);

        public override float GoldMultiplier(GoldSource source) => source == GoldSource.Tree ? TreeGoldFactor : 1f;

        public override IEnumerable<string> BannedTags => new[] { ContentTags.NeedsOre, ContentTags.NeedsGraves };

        public override DevelopmentFate StartingDevelopment(GameObject development) =>
            development.name.StartsWith("StartingHouse") ? DevelopmentFate.Remove : DevelopmentFate.Vanilla;

        public override float DecorationChance(SpawnableObject decoration, float chance)
        {
            if (decoration is House || decoration is Grave || decoration is IronVein) return 0f;
            if (decoration is TreeSpawn) return Mathf.Min(1f, chance * DruidGroveLogic.TreeChanceMultiplier);
            return chance;
        }

        public override void OnGameStart() =>
            CastleObject.AddComponent<DelayedAction>().Run(1, () => { Plant(MapDecorations.FreeStartTileCells(), StartingTrees); RefreshHaste(); });

        public override void OnWaveEnded(int level)
        {
            Plant(MapDecorations.FreeCellsOnMap(), DruidGroveLogic.Count(RegrowthPerWave(level), Random.value));
            RefreshHaste();
        }

        // New tiles bring their own trees.
        public override void OnBeforeWaveStart(int nextLevel) => RefreshHaste();

        /// <summary>Grows trees on free cells, each picked with a weight that falls off with its distance to the grove.</summary>
        private void Plant(List<Vector3> cells, int count)
        {
            if (count <= 0 || cells.Count == 0) return;
            Vector3 grove = GameHelpers.CastlePosition;
            var weights = cells.Select(c => DruidGroveLogic.GrowthWeight(Vector2.Distance(new Vector2(c.x, c.z), new Vector2(grove.x, grove.z)))).ToList();
            foreach (int i in DruidGroveLogic.PickWeighted(weights, count, () => Random.value * 0.99999))
            {
                if (MapDecorations.Spawn<TreeSpawn>(cells[i]) != null) treesGrown++;
            }
        }

        // ------------------------------------------------------------------ haste next to trees and the grove

        private static readonly HashSet<Vector2Int> treeCells = new HashSet<Vector2Int>();
        private static int treeFrame = -1;

        private static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        /// <summary>Whether a cell shares an edge with a tree or with the grove's 3x3 footprint.</summary>
        public static bool Hasted(Vector3 position)
        {
            if (treeFrame != Time.frameCount)
            {
                treeFrame = Time.frameCount;
                treeCells.Clear();
                foreach (TreeSpawn t in Object.FindObjectsOfType<TreeSpawn>()) treeCells.Add(Cell(t.transform.position));
            }
            Vector2Int c = Cell(position), g = Cell(GameHelpers.CastlePosition);
            if (DruidGroveLogic.NextToGrove(c.x - g.x, c.y - g.y)) return true;
            return treeCells.Contains(c + Vector2Int.right) || treeCells.Contains(c + Vector2Int.left)
                || treeCells.Contains(c + Vector2Int.up) || treeCells.Contains(c + Vector2Int.down);
        }

        public override float TowerAttackSpeedMultiplier(Tower t)
        {
            bool hasted = t != null && Hasted(t.transform.position);
            if (t != null) GroveHasteFx.Set(t, hasted);
            return DruidGroveLogic.HasteFactor(hasted);
        }

        /// <summary>Recomputes every tower (trees appeared or fell).</summary>
        private static void RefreshHaste()
        {
            treeFrame = -1;
            if (TowerManager.instance != null) TowerManager.instance.UpdateAllTowers();
        }

        public override string InfoText() =>
            $"Trees on the map: {Object.FindObjectsOfType<TreeSpawn>().Length}\n" +
            $"Regrowth: {RegrowthPerWave(GameHelpers.Level):0.#} tree(s) after each wave ({treesGrown} grown so far)\n" +
            $"Chopping a tree heals {HealPerChop} health and yields {TreeGoldFactor:P0} gold.\n" +
            $"Towers next to a tree or the grove: +{DruidGroveLogic.HasteBonus:P0} attack speed.";

        private static readonly AccessTools.FieldRef<TreeUI, UnityEngine.UI.Text> Description = AccessTools.FieldRefAccess<TreeUI, UnityEngine.UI.Text>("description");

        /// <summary>The chop popup names the grove's gold and healing.</summary>
        [HarmonyPostfix, HarmonyPatch(typeof(TreeUI), "Start")]
        private static void TreeUIStartPostfix(TreeUI __instance)
        {
            if (!(CastleRuntime.Behaviour is DruidGroveBehaviour) || Description(__instance) == null) return;
            int level = GameHelpers.Level;
            string text = Description(__instance).text;
            int cut = text.IndexOf('\n');
            string rest = cut >= 0 ? text.Substring(cut) : "";
            Description(__instance).text = $"Chopping this tree will currently yield {Mathf.RoundToInt(level * level * TreeGoldFactor)}g " +
                                           $"and heal {HealPerChop} health. Towers beside it lose its haste." + rest;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(TreeUI), nameof(TreeUI.Chop))]
        private static void ChopPostfix()
        {
            if (!(CastleRuntime.Behaviour is DruidGroveBehaviour grove)) return;
            if (Treasures.TreasureInventory.Owns(CastleTreasures.Ironbark) && grove.ironbarkGained < IronbarkCap)
            {
                int gain = Mathf.Min(IronbarkPerChop, IronbarkCap - grove.ironbarkGained);
                grove.ironbarkGained += gain;
                GameManager.instance.IncreaseTowerHealth(gain);
            }
            int heal = HealPerChop;
            GameManager.instance.RepairTower(heal * 10);
            GameHelpers.FloatingText(GameHelpers.CastlePosition + Vector3.up * 2.5f, $"+{heal} health", "Green");
            // The tree is destroyed at the end of this frame: recompute the towers' haste after it.
            if (grove.CastleObject != null) grove.CastleObject.AddComponent<DelayedAction>().Run(1, RefreshHaste);
        }
    }

    /// <summary>Green leaves drifting up round a tower hasted by the Druid Grove.</summary>
    internal sealed class GroveHasteFx : MonoBehaviour
    {
        private static readonly Color[] Leaves =
            { new Color(0.32f, 0.72f, 0.22f), new Color(0.56f, 0.86f, 0.3f), new Color(0.2f, 0.52f, 0.18f), new Color(0.75f, 0.92f, 0.45f) };

        private ParticleSystem ps;

        public static void Set(Tower t, bool on)
        {
            var fx = t.GetComponent<GroveHasteFx>();
            if (on && fx == null) t.gameObject.AddComponent<GroveHasteFx>();
            else if (!on && fx != null) Destroy(fx);
        }

        private void Start()
        {
            Material mat = Fx.GlowMaterial;
            if (mat == null) return;
            var go = new GameObject("TR_GroveHaste");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var gradient = new Gradient();
            var keys = new GradientColorKey[Leaves.Length];
            for (int i = 0; i < Leaves.Length; i++) keys[i] = new GradientColorKey(Leaves[i], i / (Leaves.Length - 1f));
            gradient.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = ps.emission;
            emission.rateOverTime = 4f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.42f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // flat on the ground, emitting upwards

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            // All curves of a module in the same mode (two constants), or Unity warns and drops them.
            velocity.x = velocity.y = velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.orbitalX = velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); // leaves swirl round the tower

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Fx.Cube();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        private void OnDestroy()
        {
            if (ps != null) Destroy(ps.gameObject);
        }
    }

    /// <summary>Runs an action after N frames (lets vanilla Start/Destroy calls settle first).</summary>
    internal sealed class DelayedAction : MonoBehaviour
    {
        private int frames;
        private System.Action action;

        public void Run(int afterFrames, System.Action a)
        {
            frames = afterFrames;
            action = a;
        }

        private void Update()
        {
            if (frames-- > 0) return;
            try { action?.Invoke(); }
            catch (System.Exception e) { Plugin.Log.LogError($"Delayed castle action failed: {e}"); }
            Destroy(this);
        }
    }
}
