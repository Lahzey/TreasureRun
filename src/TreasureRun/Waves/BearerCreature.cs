using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Core;
using TreasureRun.Pois;
using UnityEngine;

namespace TreasureRun.Waves
{
    /// <summary>
    /// A bearer wave's unique monster (Waves/BearerLogic, docs/custom-waves-plan.md §20): a vanilla Goblin (pathfinder,
    /// health bar, collider, death) with its art hidden and our animated voxel creature in its place. It carries its drop
    /// as part of its model: the real treasure chest (a copy of the chest prefab's mesh at its own size) or the blueprint.
    /// When it dies the drop falls off and, where it lands, becomes the chest (the real prefab, in the same pose) or the
    /// blueprint pickup. A leaked bearer takes its drop with it.
    ///  - Treasure Turtle: a hard shell, <see cref="BearerLogic.TurtleShell"/> off every hit's base damage (like fortify,
    ///    never below 1; damage over time untouched).
    ///  - Arcane Thief: stunned for <see cref="BearerLogic.ThiefStunSeconds"/> when his shield breaks (once).
    /// </summary>
    [HarmonyPatch]
    internal sealed class BearerCreature : MonoBehaviour
    {
        public static readonly HashSet<BearerCreature> Active = new HashSet<BearerCreature>();
        private static readonly HashSet<Enemy> shelled = new HashSet<Enemy>();
        private static readonly Dictionary<Enemy, BearerCreature> thieves = new Dictionary<Enemy, BearerCreature>();

        public BearerLogic.Def Def { get; private set; }
        public Enemy Enemy { get; private set; }
        /// <summary>The carried drop (the chest copy's anchor, or the blueprint part); null once it fell.</summary>
        public Transform Drop { get; private set; }
        public BearerRig Rig { get; private set; }
        public bool StunUsed { get; private set; }
        public float StunLeft => Enemy != null && Enemy.freezeTime > 0f && StunUsed ? Enemy.freezeTime : 0f;

        private void OnDestroy()
        {
            Active.Remove(this);
            if (Enemy != null) { shelled.Remove(Enemy); thieves.Remove(Enemy); }
        }

        /// <summary>Spawns a bearer outside a wave (dev console, scenarios): like the wave's, with this wave's stat factor.</summary>
        public static Enemy Spawn(BearerLogic.Def d, Waypoint at)
        {
            SpawnManager sm = SpawnManager.instance;
            GameObject host = HostPrefab(sm);
            if (sm == null || host == null || at == null) return null;
            Enemy e = sm.SpawnEnemy(host, at, 1);
            Become(e, d, CustomWaves.StatFactorNow);
            e.SetName(d.Name);
            Combat.MarkBoss(e, mini: true);
            return e;
        }

        /// <summary>The host monster: the run's Goblin (tier 1 always has it).</summary>
        public static GameObject HostPrefab(SpawnManager sm)
        {
            GameObject[] tier1 = sm != null ? sm.tier1 : null;
            return tier1?.FirstOrDefault(g => g != null && g.name == "Goblin") ?? tier1?.FirstOrDefault(g => g != null);
        }

        /// <summary>
        /// Turns a freshly spawned host into the bearer: its stats (<paramref name="factor"/>: the wave's stat factor,
        /// which the host's own stats already got), our model and its drop.
        /// </summary>
        public static BearerCreature Become(Enemy e, BearerLogic.Def d, double factor)
        {
            int S(double v) => (int)System.Math.Max(0, System.Math.Min(int.MaxValue / 4, System.Math.Round(v * factor)));
            e.baseHealth = System.Math.Max(1, S(d.Health));
            e.baseArmor = S(d.Armor);
            e.baseShield = S(d.Shield);
            e.healthRegen = S(d.HealthRegen);
            e.armorRegen = e.shieldRegen = 0;
            e.baseSpeed = d.Speed;
            e.bleedImmune = e.burnImmune = e.poisonImmune = e.slowImmune = false;
            e.level = d.Gold;
            e.bonusGoldDrop = 0;
            e.damageToTower = 1;
            e.battleCries = new BattleCry[0];
            e.deathObjectSpawn = null; // the drop falls off the model instead
            e.SetStats(1);
            e.gameObject.name = "TR_" + d.Kind;

            var box = e.GetComponent<BoxCollider>();
            if (box != null)
            {
                Vector3 size = BearerRig.ColliderSize(d.Kind);
                box.size = size;
                box.center = new Vector3(0f, size.y / 2f, 0f);
            }
            foreach (Renderer r in e.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer) && !(r is SpriteRenderer) && r.GetComponentInParent<Canvas>() == null) r.enabled = false;
            Transform bar = e.transform.Find("Health Bar");
            if (bar != null) bar.localPosition += Vector3.up * BearerRig.HealthBarLift(d.Kind);

            WalkAnimator walk = e.GetComponent<WalkAnimator>();
            Transform dir = walk != null && walk.directionalTransform != null ? walk.directionalTransform : e.transform;
            var b = e.gameObject.AddComponent<BearerCreature>();
            b.Def = d;
            b.Enemy = e;
            b.Rig = BearerRig.Build(e.gameObject, dir, d.Kind, out Transform drop);
            b.Drop = drop;
            Renderer body = b.Rig.BodyRenderer;
            if (body != null) e.renderer = body;
            Active.Add(b);
            if (d.Kind == BearerKind.TreasureTurtle) shelled.Add(e);
            if (d.Kind == BearerKind.ArcaneThief) thieves[e] = b;
            return b;
        }

        // ------------------------------------------------------------------ the turtle's shell, the thief's stun

        /// <summary>The shell counts like fortify: off the base damage of every hit (TakeDamage keeps it at least 1).</summary>
        [HarmonyPostfix, HarmonyPatch(typeof(Enemy), "FortifiedCheck")]
        private static void FortifiedCheckPostfix(Enemy __instance, ref int __result)
        {
            if (shelled.Count > 0 && shelled.Contains(__instance)) __result += BearerLogic.TurtleShell;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Enemy), nameof(Enemy.TakeDamage))]
        private static void TakeDamagePostfix(Enemy __instance)
        {
            if (thieves.Count == 0 || __instance == null || !thieves.TryGetValue(__instance, out BearerCreature b)) return;
            if (b.StunUsed || __instance.dead || __instance.shield > 0 || __instance.baseShield <= 0) return;
            b.Stun();
        }

        private void Stun()
        {
            StunUsed = true;
            Enemy.freezeTime = BearerLogic.ThiefStunSeconds;
            if (Enemy.pathfinder != null) Enemy.pathfinder.speed = 1e-6f; // at once: the pathfinder may move before the enemy's own update
            Rig?.SetStunned(BearerLogic.ThiefStunSeconds);
            GameHelpers.FloatingText(transform.position + Vector3.up * 1.4f, "STUNNED!", "Blue", 1.2f, 1.2f);
            Fx.VoxelBurst(transform.position + Vector3.up * 0.9f, new[] { new Color(0.55f, 0.95f, 1f), new Color(0.75f, 0.5f, 1f), Color.white }, 24, 0.05f, 2.6f, 0.6f, 4f);
            Plugin.Log.LogInfo($"{Def.Name}: shield broken, stunned for {BearerLogic.ThiefStunSeconds:0} s.");
        }

        // ------------------------------------------------------------------ the drop

        /// <summary>It died: the drop falls off its model (a goldified bearer still drops it).</summary>
        [HarmonyPrefix, HarmonyPatch(typeof(Enemy), "Die")]
        private static void DiePrefix(Enemy __instance)
        {
            if (__instance == null || __instance.dead) return;
            BearerCreature b = __instance.GetComponent<BearerCreature>();
            if (b != null) b.Release();
        }

        private void Release()
        {
            if (Drop == null) return;
            Transform d = Drop;
            Drop = null;
            Vector3 away = Rig != null ? Rig.DropDirection : -transform.forward;
            Vector3 walk = Rig != null ? Rig.Forward : transform.forward;
            d.SetParent(null, true);
            FallingDrop.Launch(d, Def, transform.position, walk, away);
            Plugin.Log.LogInfo($"{Def.Name} slain at {transform.position}: its {(Def.Drop == BearerDrop.Blueprint ? "blueprint" : "chest")} falls.");
        }

        /// <summary>A visual copy of the treasure chest prefab (its meshes at the prefab's own scale; nothing clickable or running).</summary>
        public static GameObject ChestCopy()
        {
            GameObject prefab = SpawnManager.instance != null ? SpawnManager.instance.treasureChest : null;
            if (prefab == null) return null;
            GameObject go = Instantiate(prefab);
            go.name = "TR_CarriedChest";
            foreach (TreasureChest tc in go.GetComponentsInChildren<TreasureChest>(true)) DestroyImmediate(tc);
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            return go;
        }

        /// <summary>The prefab's own root scale (the copy keeps it in world space wherever it is parented).</summary>
        public static Vector3 ChestScale => SpawnManager.instance != null && SpawnManager.instance.treasureChest != null
            ? SpawnManager.instance.treasureChest.transform.localScale : Vector3.one * 0.75f;
    }

    /// <summary>
    /// The drop falling off a slain bearer: it tips away from the body in an arc, tumbling, lands upright where it falls,
    /// hops once and settles. Then a chest becomes the real treasure chest (the prefab, in exactly this pose: the swap is
    /// invisible) and the blueprint becomes its pickup.
    /// </summary>
    internal sealed class FallingDrop : MonoBehaviour
    {
        public static readonly HashSet<FallingDrop> Active = new HashSet<FallingDrop>();
        private const float FallSeconds = 0.6f, HopSeconds = 0.22f;
        /// <summary>How far a drop may land beside the bearer's line (half a cell minus half a chest's width is 0.22).</summary>
        private const float LateralMax = 0.12f;

        private BearerLogic.Def def;
        private Vector3 p0, p1;
        private Quaternion q0, q1;
        private Vector3 tumbleAxis;
        private float t, arc, ground;
        private int flips;

        /// <summary>
        /// The drop lands on the path near where the bearer fell (<paramref name="at"/>): along the way it walked
        /// (<paramref name="walk"/>) as far as it is thrown, but hardly sideways, so it never ends up in the bank beside
        /// the path (a path is a cell wide; the bearer walks its middle).
        /// </summary>
        public static void Launch(Transform drop, BearerLogic.Def def, Vector3 at, Vector3 walk, Vector3 away)
        {
            var f = drop.gameObject.AddComponent<FallingDrop>();
            f.def = def;
            f.ground = at.y;
            away.y = 0f;
            walk.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = Vector3.back;
            if (walk.sqrMagnitude < 1e-4f) walk = Vector3.forward;
            away.Normalize();
            walk.Normalize();
            f.p0 = drop.position;
            f.q0 = drop.rotation;
            bool blueprint = def.Drop == BearerDrop.Blueprint;
            float dist = blueprint ? 0.3f : 0.4f;
            float onWay = Vector3.Dot(away, walk);
            Vector3 along = walk * (onWay * dist), side = (away - walk * onWay) * dist;
            if (side.magnitude > LateralMax) side = side.normalized * LateralMax;
            // Thrown sideways: it tumbles back along the path instead.
            if (Mathf.Abs(onWay) < 0.5f) along -= walk * 0.25f;
            f.p1 = new Vector3(at.x, at.y, at.z) + along + side;
            f.p1.y = at.y;
            // Lands upright, turned a little further than it was carried.
            Vector3 fwd = drop.forward;
            fwd.y = 0f;
            float yaw = fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd).eulerAngles.y : 0f;
            f.q1 = Quaternion.Euler(0f, yaw + Random.Range(-25f, 25f), 0f);
            f.tumbleAxis = Vector3.Cross(Vector3.up, away);
            f.flips = blueprint ? 1 : 0;
            f.arc = blueprint ? 0.35f : 0.22f;
            Active.Add(f);
        }

        private void OnDestroy() => Active.Remove(this);

        private void Update()
        {
            t += Time.deltaTime;
            if (t < FallSeconds)
            {
                float u = t / FallSeconds;
                float e = u * u * (3f - 2f * u);
                Vector3 p = Vector3.Lerp(p0, p1, u);
                p.y = Mathf.Lerp(p0.y, p1.y, u * u) + arc * 4f * u * (1f - u);
                // Tips away from the body as it goes; a blueprint turns over once in the air.
                float tip = flips > 0 ? 360f * flips * e : 55f * Mathf.Sin(Mathf.PI * u);
                transform.SetPositionAndRotation(p, Quaternion.AngleAxis(tip, tumbleAxis) * Quaternion.Slerp(q0, q1, e));
                return;
            }
            float h = (t - FallSeconds) / HopSeconds;
            if (h < 1f)
            {
                if (h - Time.deltaTime / HopSeconds <= 0f) Land();
                float hop = (def.Drop == BearerDrop.Blueprint ? 0.04f : 0.05f) * 4f * h * (1f - h);
                transform.SetPositionAndRotation(p1 + Vector3.up * hop, Quaternion.AngleAxis(6f * Mathf.Sin(Mathf.PI * h * 2f), tumbleAxis) * q1);
                return;
            }
            Settle();
        }

        private void Land()
        {
            Color[] dust = { new Color(0.55f, 0.47f, 0.36f), new Color(0.68f, 0.6f, 0.47f), new Color(0.42f, 0.36f, 0.28f) };
            Fx.VoxelBurst(p1 + Vector3.up * 0.05f, dust, def.Drop == BearerDrop.Blueprint ? 6 : 14, 0.05f, 1.4f, 0.45f, 6f);
        }

        private void Settle()
        {
            transform.SetPositionAndRotation(p1, q1);
            if (def.Drop == BearerDrop.Blueprint)
            {
                BlueprintPickup.Become(gameObject);
                Destroy(this);
                return;
            }
            GameObject prefab = SpawnManager.instance != null ? SpawnManager.instance.treasureChest : null;
            if (prefab != null)
            {
                // The chest copy's anchor holds the copy at the prefab's pose: the real chest takes its place exactly.
                Transform copy = transform.childCount > 0 ? transform.GetChild(0) : transform;
                Instantiate(prefab, copy.position, copy.rotation);
            }
            Destroy(gameObject);
        }
    }
}
