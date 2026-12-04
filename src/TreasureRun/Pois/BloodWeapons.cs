using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Ascensions.Phase1;
using TreasureRun.Audio;
using TreasureRun.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TreasureRun.Pois
{
    /// <summary>
    /// The entombed tower's attack (docs/poi-plan.md §10): one per kind of attacking tower, each echoing the entombed
    /// tower's own (<see cref="BloodRitualLogic.Defs"/>). Fixed damage by wave through <see cref="BloodRitual.Hit"/>. Ticks
    /// every frame; attacks only during waves, its looks carry on between them.
    /// </summary>
    public abstract class BloodWeapon
    {
        public const string SoundShatter = "ascensions/icicle_cannon/icicle_shatter";
        public const string SoundLance = "pois/blood_ritual/lance", SoundErupt = "pois/blood_ritual/erupt", SoundZap = "pois/blood_ritual/zap",
                            SoundJet = "pois/blood_ritual/jet", SoundRot = "pois/blood_ritual/rot", SoundSaw = "pois/blood_ritual/saw",
                            SoundDrain = "pois/blood_ritual/drain", SoundRoll = "pois/blood_ritual/roll", SoundBlade = "pois/blood_ritual/blade",
                            SoundMoon = "pois/blood_ritual/moon", SoundRaven = "pois/blood_ritual/raven", SoundRay = "pois/blood_ritual/ray",
                            SoundVolley = "pois/blood_ritual/volley", SoundStorm = "pois/blood_ritual/storm", SoundStrike = "pois/blood_ritual/strike",
                            SoundRockBurst = "pois/blood_ritual/rock_burst", SoundRockBlast = "pois/blood_ritual/rock_blast", SoundThornLand = "pois/blood_ritual/thorn_land";
        public const string ModelLance = "pois/blood_ritual/lance", ModelComet = "pois/blood_ritual/comet", ModelIcicle = "pois/blood_ritual/icicle",
                            ModelWhirl = "pois/blood_ritual/whirl", ModelFlask = "pois/blood_ritual/flask", ModelThorn = "pois/blood_ritual/thorn", ModelBoulder = "pois/blood_ritual/boulder",
                            ModelBlade = "pois/blood_ritual/blade", ModelRaven = "pois/blood_ritual/raven", ModelWing = "pois/blood_ritual/raven_wing";

        protected BloodRitual R;
        protected BloodAttackDef D;
        private float cooldown;

        /// <summary>Attacks so far (scenarios).</summary>
        public int Attacks { get; private set; }

        public static BloodWeapon Create(BloodRitual r, BloodAttack a)
        {
            BloodWeapon w;
            switch (a)
            {
                case BloodAttack.Comet: w = new CometWeapon(); break;
                case BloodAttack.Storm: w = new StormWeapon(); break;
                case BloodAttack.Hail: w = new HailWeapon(); break;
                case BloodAttack.Boil: w = new BoilWeapon(); break;
                case BloodAttack.Rot: w = new RotWeapon(); break;
                case BloodAttack.Saws: w = new WhirlWeapon(); break;
                case BloodAttack.Thorns: w = new ThornWeapon(); break;
                case BloodAttack.Feast: w = new FeastWeapon(); break;
                case BloodAttack.Boulder: w = new BoulderWeapon(); break;
                case BloodAttack.Blade: w = new BladeWeapon(); break;
                case BloodAttack.Moon: w = new MoonWeapon(); break;
                case BloodAttack.Ravens: w = new RavenWeapon(); break;
                case BloodAttack.Ray: w = new JudgementWeapon(); break;
                default: w = new LanceWeapon(); break;
            }
            w.R = r;
            w.D = BloodRitualLogic.Def(a);
            w.Init();
            return w;
        }

        /// <param name="combat">A wave is on (attacks); otherwise only the looks run.</param>
        public void Tick(float dt, bool combat)
        {
            Idle(dt, combat);
            if (!combat) { cooldown = Mathf.Min(cooldown, 0.5f); return; }
            cooldown -= dt;
            if (cooldown > 0f) return;
            if (Fire()) { cooldown += (float)D.Interval; Attacks++; }
            else cooldown = 0.1f; // nothing in reach: look again shortly
        }

        protected virtual void Init() { }
        /// <summary>Removes what the attack keeps standing (its jet, beam, moon, ravens, thorns).</summary>
        public virtual void Dispose() { }
        /// <summary>One attack; false if there was nothing to attack.</summary>
        protected abstract bool Fire();
        /// <summary>Every frame: looks, continuous attacks (a jet, a beam), things in flight.</summary>
        protected virtual void Idle(float dt, bool combat) { }

        protected static int Wave => Mathf.Max(1, GameHelpers.Level);
        protected int Damage => Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(D.Attack, Wave), Wave);
        protected int Hit(Enemy e, float scale = 1f) => R.Hit(e, Mathf.Max(1, Mathf.RoundToInt(Damage * scale)), D.Health, D.Armor, D.Shield);
        /// <summary>A hit with another part of the attack (its own damage factor and multipliers).</summary>
        protected int HitPart(Enemy e, BloodAttackDef part, float scale = 1f) =>
            R.Hit(e, Mathf.Max(1, Mathf.RoundToInt(Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(part, Wave), Wave) * scale)), part.Health, part.Armor, part.Shield);
        protected int HitAll(Vector3 at, float radius, float scale = 1f)
        {
            int n = 0;
            foreach (Enemy e in Combat.EnemiesInRadius(at, radius)) if (Valid(e)) { Hit(e, scale); n++; }
            return n;
        }

        protected static bool Valid(Enemy e) => Combat.IsAlive(e) && !WizardSpells.IsGoldified(e);

        protected List<Enemy> InReach(float? range = null)
        {
            List<Enemy> l = R.InReach(range ?? (float)D.Range);
            l.RemoveAll(e => !Valid(e));
            return l;
        }

        protected static float Progress(Enemy e) => e.pathfinder != null ? e.pathfinder.distanceFromEnd : float.MaxValue;

        protected static Enemy Furthest(List<Enemy> l)
        {
            Enemy best = null;
            foreach (Enemy e in l) if (best == null || Progress(e) < Progress(best)) best = e;
            return best;
        }

        protected Enemy Nearest(List<Enemy> l, Vector3 to)
        {
            Enemy best = null;
            float bd = float.MaxValue;
            foreach (Enemy e in l)
            {
                Vector3 d = e.transform.position - to;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = e; }
            }
            return best;
        }

        protected static Enemy Toughest(List<Enemy> l)
        {
            Enemy best = null;
            foreach (Enemy e in l) if (best == null || Combat.CurrentHp(e) > Combat.CurrentHp(best)) best = e;
            return best;
        }

        /// <summary>The monster with the most others within <paramref name="radius"/> (ties: furthest along).</summary>
        protected static Enemy LargestGroup(List<Enemy> l, float radius)
        {
            Enemy best = null;
            int bestN = -1;
            float r2 = radius * radius;
            foreach (Enemy a in l)
            {
                int n = 0;
                foreach (Enemy b in l)
                {
                    Vector3 d = a.transform.position - b.transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude <= r2) n++;
                }
                if (n > bestN || n == bestN && Progress(a) < Progress(best)) { best = a; bestN = n; }
            }
            return best;
        }

        /// <summary>Where a monster will be in <paramref name="seconds"/> (on its path).</summary>
        protected static Vector3 Ahead(Enemy e, float seconds)
        {
            try { return e.pathfinder != null && e.pathfinder.currentWaypoint != null ? e.GetFuturePosition(seconds) : e.transform.position; }
            catch { return e.transform.position; }
        }

        protected static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>
        /// A path back up from a monster towards where the monsters come from, as points, at least <paramref name="length"/>
        /// long where the path allows (a random branch at splits).
        /// </summary>
        protected static List<Vector3> BackUpThePath(Enemy e, float length)
        {
            var pts = new List<Vector3> { Flat(e.transform.position) };
            Waypoint ahead = e.pathfinder != null ? e.pathfinder.currentWaypoint : null;
            Waypoint[] back = ahead != null ? ahead.GetPreviousWaypoints() : new Waypoint[0];
            Waypoint w = back.Length > 0 ? back[Random.Range(0, back.Length)] : null;
            float total = 0f;
            int guard = 0;
            while (w != null && total < length && guard++ < 30)
            {
                Vector3 p = Flat(w.transform.position);
                float seg = Vector3.Distance(pts[pts.Count - 1], p);
                if (total + seg > length)
                {
                    pts.Add(Vector3.Lerp(pts[pts.Count - 1], p, (length - total) / Mathf.Max(0.01f, seg)));
                    total = length;
                    break;
                }
                pts.Add(p);
                total += seg;
                Waypoint[] prev = w.GetPreviousWaypoints();
                w = prev.Length > 0 ? prev[Random.Range(0, prev.Length)] : null;
            }
            return pts;
        }

        /// <summary>Monsters within <paramref name="radius"/> of the segment a-b (horizontal).</summary>
        protected static List<Enemy> AlongSegment(Vector3 a, Vector3 b, float radius) => SegmentQuery.Along(a, b, radius);
    }

    // ====================================================================== Ballista: Blood Volley

    /// <summary>
    /// Bolts of frozen blood raining out of small red sigils over the three monsters furthest along, five a second on
    /// each, under a great sigil over the ritual while it fires. The targets are chosen again every volley.
    /// </summary>
    internal sealed class LanceWeapon : BloodWeapon
    {
        private const float SigilHeight = 2.1f, BoltScale = 0.25f;
        private readonly Dictionary<Enemy, MagicCircle> sigils = new Dictionary<Enemy, MagicCircle>();
        private MagicCircle great;
        private float firing;
        private int volleys;

        private Vector3 GreatAt => R.Crown + Vector3.up * 0.6f;

        protected override void Idle(float dt, bool combat)
        {
            firing = Mathf.Max(0f, firing - dt);
            if (great != null) great.Fade(firing > 0f);
            if (firing > 0f) return;
            foreach (MagicCircle s in sigils.Values) if (s != null) s.Fade(false);
        }

        public override void Dispose()
        {
            foreach (MagicCircle s in sigils.Values) if (s != null) UnityEngine.Object.Destroy(s.gameObject);
            sigils.Clear();
            if (great != null) UnityEngine.Object.Destroy(great.gameObject);
        }

        protected override bool Fire()
        {
            List<Enemy> reach = InReach();
            if (reach.Count == 0) return false;
            reach.Sort((a, b) => Progress(a).CompareTo(Progress(b)));
            var aimed = new HashSet<Enemy>();
            for (int i = 0; i < Mathf.Min(BloodRitualLogic.LanceTargets, reach.Count); i++)
            {
                Enemy e = reach[i];
                aimed.Add(e);
                if (!sigils.TryGetValue(e, out MagicCircle s) || s == null)
                    sigils[e] = s = MagicCircle.Make(Vector3.zero, 0.42f, BloodFx.BloodLight, -110f, e.transform, SigilHeight);
                s.Fade(true);
                Vector3 from = s.transform.position + new Vector3(Random.Range(-0.15f, 0.15f), -0.05f, Random.Range(-0.15f, 0.15f));
                BloodMissile.Launch(ModelLance, BoltScale, from, e, e.transform.position, 0.17f, 0f, 0f, p => Land(e, p), null, 0.035f, 0.16f, 0.1f);
            }
            var gone = new List<Enemy>();
            foreach (KeyValuePair<Enemy, MagicCircle> kv in sigils)
            {
                if (kv.Value == null) gone.Add(kv.Key);
                else if (!aimed.Contains(kv.Key)) kv.Value.Fade(false);
            }
            foreach (Enemy e in gone) sigils.Remove(e);
            firing = 0.45f;
            if (great == null) great = MagicCircle.Make(GreatAt, 1.6f, BloodFx.Blood, 30f);
            great.Fade(true);
            if (volleys++ % 2 == 0) SoundLibrary.Play(SoundVolley, R.Crown, 1f, 0.12f, 3);
            return true;
        }

        private void Land(Enemy e, Vector3 at)
        {
            if (Valid(e))
            {
                Hit(e);
                BloodFx.Splash(at, 0.35f);
            }
            BloodFx.ShardBurst(at, 3, 1.3f);
        }
    }

    // ====================================================================== Mortar: Blood Comet

    /// <summary>A great comet of frozen blood hurled at the largest group: it bursts into a wide ring of spikes.</summary>
    internal sealed class CometWeapon : BloodWeapon
    {
        private int step;

        protected override bool Fire()
        {
            Enemy target = LargestGroup(InReach(), (float)D.Area * 0.5f);
            if (target == null) return false;
            Vector3 from = R.Crown;
            float flight = 0.9f + 0.05f * Vector3.Distance(from, target.transform.position);
            Vector3 aim = Ahead(target, flight) + Vector3.up * 0.3f;
            BloodMissile.Launch(ModelComet, 0.6f, from, null, aim, flight, 3f, 260f, Land, Embers, 0.3f, 1.2f, 0.45f);
            Bloom.Spawn(from, BloodFx.BloodLight, 1.6f, 0.3f);
            SoundLibrary.Play(SoundLance, from, 1f, 0.15f, 3);
            return true;
        }

        /// <summary>The comet sheds burning shards of blood as it flies.</summary>
        private void Embers(Vector3 a, Vector3 b)
        {
            if (step++ % 2 == 0) Fx.VoxelBurst(b, BloodFx.Shards, 2, 0.07f, 0.7f, 0.6f, 4f);
        }

        private void Land(Vector3 at)
        {
            Vector3 ground = new Vector3(at.x, Mathf.Max(0f, at.y - 0.3f), at.z);
            HitAll(ground, (float)D.Area);
            BloodFx.Eruption(ground, (float)D.Area * 0.85f, 22, 1.3f, 0.45f);
            ShockRing.Spawn(ground, (float)D.Area, BloodFx.BloodLight);
            Bloom.Spawn(ground + Vector3.up * 0.5f, BloodFx.BloodLight, 4f, 0.4f);
            SoundLibrary.PlayLoud(SoundRockBlast, ground, 0.75f, 9f);
        }
    }

    // ====================================================================== Tesla Coil: Crimson Storm

    /// <summary>
    /// A storm round the spikes: red motes whirl through its reach and small red lightning flickers on the ground;
    /// everything in it takes a little damage twice a second, and every 3 seconds a great bolt from the top of the
    /// crystal strikes the monster with the most health, armor and shield left.
    /// </summary>
    internal sealed class StormWeapon : BloodWeapon
    {
        private ParticleSystem swirl, cloud;
        private MeshRenderer crownGlow;
        private SoundLoop rumble;
        private float strike = 1f, crackle;

        protected override void Init()
        {
            float range = (float)D.Range;
            swirl = SoulFx.Particles("TR_StormSwirl", R.transform, BloodFx.BloodLight, false);
            swirl.transform.position = R.Slot + Vector3.up * 0.4f;
            var main = swirl.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(BloodFx.BloodLight, BloodFx.Blood);
            main.maxParticles = 500;
            var shape = swirl.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = range;
            shape.radiusThickness = 0.8f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = swirl.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.7f);
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var em = swirl.emission;
            em.rateOverTime = 0f;
            swirl.Play();

            cloud = SoulFx.Particles("TR_StormCloud", R.transform, new Color(0.35f, 0.03f, 0.06f, 0.55f), false);
            cloud.transform.position = R.Crown + Vector3.up * 1.1f;
            var cm = cloud.main;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            cm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.02f, 0.05f, 0.6f), new Color(0.55f, 0.08f, 0.12f, 0.45f));
            var cs = cloud.shape;
            cs.shapeType = ParticleSystemShapeType.Sphere;
            cs.radius = 0.7f;
            cs.scale = new Vector3(1.4f, 0.35f, 1.4f);
            var cv = cloud.velocityOverLifetime;
            cv.enabled = true;
            cv.space = ParticleSystemSimulationSpace.Local;
            cv.orbitalY = new ParticleSystem.MinMaxCurve(0.9f);
            cv.x = cv.y = cv.z = new ParticleSystem.MinMaxCurve(0f);
            var ce = cloud.emission;
            ce.rateOverTime = 0f;
            cloud.Play();

            crownGlow = SoulFx.GlowBillboard("TR_StormCharge", R.transform, BloodFx.BloodLight, 0.4f);
            crownGlow.transform.position = R.Crown;
        }

        public override void Dispose()
        {
            if (swirl != null) UnityEngine.Object.Destroy(swirl.gameObject);
            if (cloud != null) UnityEngine.Object.Destroy(cloud.gameObject);
            if (crownGlow != null) UnityEngine.Object.Destroy(crownGlow.gameObject);
            if (rumble != null) UnityEngine.Object.Destroy(rumble.gameObject);
        }

        protected override void Idle(float dt, bool combat)
        {
            if (swirl == null) return;
            var em = swirl.emission;
            em.rateOverTime = combat ? 70f : 14f;
            var ce = cloud.emission;
            ce.rateOverTime = combat ? 7f : 2.5f;
            if (combat && rumble == null) rumble = SoundLoop.Start(SoundStorm, R.transform, 1f, 6f);
            if (!combat && rumble != null) { UnityEngine.Object.Destroy(rumble.gameObject); rumble = null; }

            // Small lightning flickering on the ground in the storm's reach.
            if ((crackle -= dt) <= 0f)
            {
                crackle = combat ? Random.Range(0.08f, 0.3f) : Random.Range(0.6f, 1.4f);
                Crackle();
            }

            // The great strike charges in the crown.
            if (combat)
            {
                Sparks(dt);
                strike -= dt;
                if (strike <= 0f) strike = Strike() ? (float)BloodRitualLogic.StormStrikeInterval : 0.1f;
            }
            else strike = Mathf.Min(strike, 1f);
            float charge = combat ? Mathf.Clamp01(1f - strike / 0.8f) : 0f;
            crownGlow.transform.position = R.Crown;
            crownGlow.transform.localScale = Vector3.one * (0.25f + 0.9f * charge + 0.05f * Mathf.Sin(Time.time * 20f));
            SoulFx.SetColor(crownGlow, new Color(BloodFx.BloodLight.r, BloodFx.BloodLight.g, BloodFx.BloodLight.b, 0.25f + 0.7f * charge));
        }

        private void Crackle()
        {
            float range = (float)D.Range;
            Vector2 d = Random.insideUnitCircle * range * 0.95f;
            Vector3 p = R.Slot + new Vector3(d.x, 0f, d.y);
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            Color c = new Color(BloodFx.BloodLight.r, BloodFx.BloodLight.g, BloodFx.BloodLight.b, 0.7f);
            if (Random.value < 0.6f)
                Phase1Kit.Bolt(p + Vector3.up * Random.Range(0.6f, 1.3f) + Random.insideUnitSphere * 0.2f, p + Vector3.up * 0.03f, c, 0.028f, 0.12f, 5);
            else
            {
                Vector3 off = Random.insideUnitSphere * 0.6f;
                off.y = 0f;
                Phase1Kit.Bolt(p + Vector3.up * 0.08f - off, p + Vector3.up * 0.08f + off, c, 0.022f, 0.1f, 5);
            }
            Fx.Burst(p + Vector3.up * 0.05f, BloodFx.BloodLight, 2, 0.04f, 1f);
        }

        /// <summary>The storm wears down everything in its reach.</summary>
        protected override bool Fire()
        {
            List<Enemy> reach = InReach();
            if (reach.Count == 0) return false;
            foreach (Enemy e in reach)
            {
                Hit(e);
                if (Random.value < 0.4f) Fx.Burst(e.transform.position + Vector3.up * 0.3f, BloodFx.BloodLight, 2, 0.04f, 1.2f);
            }
            return true;
        }

        private float sparks;

        /// <summary>
        /// Monsters caught in the storm are grounded by it: little red lightning crawls round their bodies and runs down
        /// them into the floor, where it splits and crackles round their feet.
        /// </summary>
        private void Sparks(float dt)
        {
            if ((sparks -= dt) > 0f) return;
            sparks = 0.06f;
            Color c = new Color(1f, 0.22f, 0.24f, 1f), glow = new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, 0.55f);
            foreach (Enemy e in InReach())
            {
                if (Random.value > 0.55f) continue;
                Vector3 feet = e.transform.position + Vector3.up * 0.03f;
                // Round the body: an arc between two points on a ring about it.
                float a = Random.Range(0f, Mathf.PI * 2f), b = a + Random.Range(1.2f, 2.6f), r = Random.Range(0.17f, 0.26f);
                Vector3 p = feet + new Vector3(Mathf.Cos(a) * r, Random.Range(0.15f, 0.6f), Mathf.Sin(a) * r);
                Vector3 q = feet + new Vector3(Mathf.Cos(b) * r, Random.Range(0.15f, 0.6f), Mathf.Sin(b) * r);
                Phase1Kit.Bolt(p, q, glow, 0.07f, 0.1f, 4);
                Phase1Kit.Bolt(p, q, c, 0.03f, 0.1f, 4);
                if (Random.value > 0.6f) continue;
                // Down the body into the floor, then out along it round the feet.
                Vector3 top = feet + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(0.45f, 0.65f), Random.Range(-0.12f, 0.12f));
                Phase1Kit.Bolt(top, feet, glow, 0.09f, 0.12f, 5);
                Phase1Kit.Bolt(top, feet, c, 0.038f, 0.12f, 5);
                Phase1Kit.Bolt(top, feet, Color.white, 0.012f, 0.08f, 5);
                for (int k = 0; k < 3; k++)
                {
                    float f = Random.Range(0f, Mathf.PI * 2f);
                    Phase1Kit.Bolt(feet, feet + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * Random.Range(0.2f, 0.4f), c, 0.028f, 0.1f, 3);
                }
                Fx.Burst(feet, BloodFx.BloodLight, 3, 0.045f, 1.2f);
                Bloom.Spawn(feet + Vector3.up * 0.05f, BloodFx.BloodLight, 0.45f, 0.12f);
            }
        }

        /// <summary>The great strike from the top of the crystal at the monster with the most health, armor and shield left.</summary>
        private bool Strike()
        {
            Enemy target = Toughest(InReach());
            if (target == null) return false;
            Vector3 from = R.Crown, to = target.transform.position + Vector3.up * 0.3f;
            Phase1Kit.Bolt(from, to, BloodFx.Blood, 0.55f, 0.25f, 10);
            Phase1Kit.Bolt(from, to, BloodFx.BloodLight, 0.26f, 0.35f, 12);
            Phase1Kit.Bolt(from, to, Color.white, 0.09f, 0.35f, 12);
            Vector3 ground = new Vector3(to.x, target.transform.position.y, to.z);
            Vector3 mid = Vector3.Lerp(from, to, Random.Range(0.4f, 0.7f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 off = Random.insideUnitSphere * 1.4f;
                off.y = 0f;
                Phase1Kit.Bolt(mid, ground + off, BloodFx.BloodLight, 0.07f, 0.2f, 7);
            }
            XRayFlash.Flash(target, 0.15f);
            HitPart(target, D.Second);
            Bloom.Spawn(to, BloodFx.BloodLight, 3.6f, 0.45f);
            Bloom.Spawn(to, Color.white, 1.4f, 0.2f);
            Bloom.Spawn(from, BloodFx.BloodLight, 2.2f, 0.3f);
            GroundFlash.Spawn(ground, BloodFx.BloodLight, 2.6f, 0.5f);
            ShockRing.Spawn(ground, 1.3f, BloodFx.BloodLight);
            BloodFx.ShardBurst(to, 12, 3f);
            SoundLibrary.PlayLoud(SoundStrike, to, 0.95f, 10f);
            return true;
        }
    }

    // ====================================================================== Frost Keep: Blood Hail

    /// <summary>
    /// Icicles of frozen blood falling on the path round it out of a red snow that drifts down over its whole reach; what
    /// they hit may freeze for a moment.
    /// </summary>
    internal sealed class HailWeapon : BloodWeapon
    {
        private static readonly AccessTools.FieldRef<Enemy, float> freezeTime = AccessTools.FieldRefAccess<Enemy, float>("freezeTime");
        private ParticleSystem snow;

        protected override void Init()
        {
            snow = SoulFx.Particles("TR_BloodSnow", R.transform, BloodFx.Ice, true);
            snow.transform.position = R.Slot + Vector3.up * 3.2f;
            var main = snow.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 4.8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.8f, 0.9f), new Color(0.85f, 0.12f, 0.16f, 0.9f));
            main.maxParticles = 600;
            var shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = (float)D.Range;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = snow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.85f, -0.6f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var em = snow.emission;
            em.rateOverTime = 0f;
            snow.Play();
        }

        public override void Dispose()
        {
            if (snow != null) UnityEngine.Object.Destroy(snow.gameObject);
        }

        protected override void Idle(float dt, bool combat)
        {
            if (snow == null) return;
            var em = snow.emission;
            em.rateOverTime = combat ? 80f : 20f;
        }

        protected override bool Fire()
        {
            List<Enemy> reach = InReach();
            if (reach.Count == 0) return false;
            Enemy e = reach[Random.Range(0, reach.Count)];
            Vector3 at = Flat(Ahead(e, 0.5f)) + new Vector3(Random.Range(-0.35f, 0.35f), e.transform.position.y, Random.Range(-0.35f, 0.35f));
            Faller.Drop(ModelIcicle, 0.3f, at, 3.6f, 0.5f, () => Impact(at));
            return true;
        }

        private void Impact(Vector3 at)
        {
            foreach (Enemy e in Combat.EnemiesInRadius(at, (float)D.Area))
            {
                if (!Valid(e)) continue;
                Hit(e);
                if (Combat.IsAlive(e) && Random.value < D.Freeze && freezeTime(e) <= 0f) e.Freeze();
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 off = Random.insideUnitSphere * 0.3f;
                off.y = 0f;
                BloodFx.Spike(at + off, Random.Range(0.22f, 0.32f), off, 0.2f, true, 0, 0.08f);
            }
            BloodFx.ShardBurst(at + Vector3.up * 0.1f, 8, 2f);
            GroundFlash.Spawn(at, BloodFx.Ice, (float)D.Area * 2.2f, 0.35f);
            SoundLibrary.Play(SoundShatter, at, 1f, 0.12f, 4);
        }
    }

    // ====================================================================== Flame Thrower: Boiling Blood

    /// <summary>
    /// Four jets of scalding blood, one from the flame on each pillar, each burning through everything between it and
    /// its own prey five times a second: the monster furthest along, the softest (least shield, then least armor, then
    /// the most health), the one nearest death, and the fastest. Mostly that is four monsters.
    /// </summary>
    internal sealed class BoilWeapon : BloodWeapon
    {
        private enum Prey { Furthest, Softest, Weakest, Fastest }

        private sealed class Jet
        {
            public int Pillar;
            public Prey Prey;
            public ParticleSystem Spray, Steam;
            public Enemy Target;
        }

        private readonly Jet[] jets = new Jet[4];
        private SoundLoop hiss;
        private const float Life = 0.26f;

        /// <summary>Streak widths and lengths (world units): the length lies ahead of the particle, along its flight.</summary>
        private const float MinWidth = 0.03f, MaxWidth = 0.075f, MinLength = 0.35f, MaxLength = 0.75f;

        private static Mesh streak;

        /// <summary>
        /// A unit streak: two crossed quads (so it shows from any side) from its origin forward along +z. Drawn as a mesh
        /// particle turned along its velocity, its tail is where the particle is: born at the orb, it leaves exactly from
        /// it (a stretched billboard trails its streak behind the particle, so at birth it poked out behind the orb).
        /// </summary>
        private static Mesh Streak()
        {
            if (streak != null) return streak;
            streak = new Mesh { name = "TR_BloodStreak" };
            streak.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 0f, 1f), new Vector3(-0.5f, 0f, 1f),
                new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 1f), new Vector3(0f, -0.5f, 1f),
            });
            // No vertex colours (like the voxel bursts' cube): the particle's own colour then comes through.
            streak.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                                                 new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            streak.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 }, 0);
            streak.RecalculateNormals();
            streak.RecalculateBounds();
            return streak;
        }

        protected override void Init()
        {
            for (int i = 0; i < jets.Length; i++)
                jets[i] = new Jet { Pillar = i, Prey = (Prey)i, Spray = Spray(), Steam = Steam() };
        }

        /// <summary>
        /// The jet: fast streaks of blood (particles stretched along their flight), from faint to fully opaque, in dark,
        /// red and bright shades; solid colour (no soft glow), so the opaque ones read as liquid.
        /// </summary>
        private ParticleSystem Spray()
        {
            ParticleSystem jet = SoulFx.Particles("TR_BoilJet", null, BloodFx.Blood, true);
            var main = jet.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(Life * 0.85f, Life);
            main.startSpeed = 16f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(MinWidth, MaxWidth);
            main.startSizeY = new ParticleSystem.MinMaxCurve(MinWidth, MaxWidth);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(MinLength, MaxLength);
            main.maxParticles = 400;
            var shades = new Gradient();
            shades.SetKeys(new[] { new GradientColorKey(BloodFx.BloodDark, 0f), new GradientColorKey(BloodFx.Blood, 0.45f), new GradientColorKey(BloodFx.Blood, 0.75f), new GradientColorKey(BloodFx.BloodLight, 1f) },
                           new[] { new GradientAlphaKey(0.2f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0.5f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(shades) { mode = ParticleSystemGradientMode.RandomColor };
            var shape = jet.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 2.5f;
            shape.radius = 0.04f;
            // A very brief fade in, from nothing to full in the first 5% of its life (13 ms); out over the last fifth.
            var col = jet.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var size = jet.sizeOverLifetime;
            size.enabled = false;
            var r = jet.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Fx.GlowMaterial;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Streak();
            r.alignment = ParticleSystemRenderSpace.Velocity;
            var em = jet.emission;
            em.rateOverTime = 0f;
            jet.Play();
            jet.transform.SetParent(R.transform, true);
            return jet;
        }

        private ParticleSystem Steam()
        {
            ParticleSystem steam = SoulFx.Particles("TR_BoilSteam", null, new Color(1f, 0.82f, 0.82f, 0.45f), true);
            var sm = steam.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            sm.gravityModifier = -0.15f;
            var ss = steam.shape;
            ss.shapeType = ParticleSystemShapeType.Sphere;
            ss.radius = 0.22f;
            var se = steam.emission;
            se.rateOverTime = 0f;
            steam.Play();
            steam.transform.SetParent(R.transform, true);
            return steam;
        }

        private bool InRange(Enemy e) => e != null && Valid(e) && Flat(e.transform.position - R.Slot).magnitude <= D.Range + 0.4f;

        protected override void Idle(float dt, bool combat)
        {
            bool any = false;
            foreach (Jet j in jets)
            {
                if (j?.Spray == null) continue;
                if (!combat || !InRange(j.Target)) j.Target = null;
                bool on = j.Target != null;
                any |= on;
                var em = j.Spray.emission;
                em.rateOverTime = on ? 110f : 0f;
                var se = j.Steam.emission;
                se.rateOverTime = on ? 18f : 0f;
                if (!on) continue;
                Vector3 from = R.PillarFlame(j.Pillar), to = j.Target.transform.position + Vector3.up * 0.25f;
                j.Spray.transform.position = from;
                j.Spray.transform.rotation = Quaternion.LookRotation((to - from).normalized, Vector3.up);
                var main = j.Spray.main;
                float speed = Vector3.Distance(from, to) / Life;
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.97f, speed * 1.06f);
                j.Steam.transform.position = to;
            }
            if (any && hiss == null) hiss = SoundLoop.Start(SoundJet, R.transform, 1f, 4f);
            if (!any && hiss != null) { UnityEngine.Object.Destroy(hiss.gameObject); hiss = null; }
            if (hiss != null) hiss.transform.position = R.Slot + Vector3.up * 1f;
        }

        public override void Dispose()
        {
            foreach (Jet j in jets)
            {
                if (j == null) continue;
                if (j.Spray != null) UnityEngine.Object.Destroy(j.Spray.gameObject);
                if (j.Steam != null) UnityEngine.Object.Destroy(j.Steam.gameObject);
            }
            if (hiss != null) UnityEngine.Object.Destroy(hiss.gameObject);
        }

        protected override bool Fire()
        {
            List<Enemy> reach = InReach();
            if (reach.Count == 0) return false;
            foreach (Jet j in jets)
            {
                j.Target = Choose(j.Prey, reach, j.Target);
                if (j.Target == null) continue;
                Vector3 a = Flat(R.PillarFlame(j.Pillar)), t = Flat(j.Target.transform.position);
                Vector3 dir = (t - a).normalized;
                // Through its prey and a little beyond: everything in the way is scalded.
                foreach (Enemy e in AlongSegment(a, t + dir * 1.2f, 0.5f)) Hit(e);
            }
            return true;
        }

        /// <summary>A jet's prey: the best by its rule, keeping the one it has while it is as good (no flicker between equals).</summary>
        private static Enemy Choose(Prey rule, List<Enemy> reach, Enemy current)
        {
            Enemy best = null;
            foreach (Enemy e in reach) if (best == null || Better(rule, e, best) > 0) best = e;
            return current != null && reach.Contains(current) && Better(rule, current, best) >= 0 ? current : best;
        }

        /// <summary>Positive if <paramref name="a"/> suits the rule better than <paramref name="b"/>, 0 if as well.</summary>
        private static int Better(Prey rule, Enemy a, Enemy b)
        {
            switch (rule)
            {
                case Prey.Softest:
                    if (a.shield != b.shield) return b.shield.CompareTo(a.shield);
                    if (a.armor != b.armor) return b.armor.CompareTo(a.armor);
                    return a.health.CompareTo(b.health);
                case Prey.Weakest:
                    return Combat.CurrentHp(b).CompareTo(Combat.CurrentHp(a));
                case Prey.Fastest:
                    return Speed(a).CompareTo(Speed(b));
                default:
                    return Progress(b).CompareTo(Progress(a));
            }
        }

        private static float Speed(Enemy e) => e.pathfinder != null ? Mathf.Round(e.pathfinder.speed * 100f) / 100f : 0f;
    }

    // ====================================================================== Poison Sprayer: Blood Rot

    /// <summary>Flasks of rotten blood lobbed at groups: each shatters into a pool of rot on the path that eats at what wades through.</summary>
    internal sealed class RotWeapon : BloodWeapon
    {
        protected override bool Fire()
        {
            Enemy target = LargestGroup(InReach(), (float)D.Area);
            if (target == null) return false;
            Vector3 from = R.Crown;
            float flight = 0.6f + 0.04f * Vector3.Distance(from, target.transform.position);
            Vector3 aim = Ahead(target, flight + 0.6f);
            BloodMissile.Launch(ModelFlask, 0.32f, from, null, aim + Vector3.up * 0.15f, flight, 1.6f, 240f, p => RotPool.Spawn(this, Flat(p), (float)D.Area),
                                null, 0.05f, 0.25f);
            SoundLibrary.Play(SoundLance, from, 0.5f, 0.2f, 3);
            return true;
        }

        internal void Tick(Vector3 at, float radius) => HitAll(at, radius);
    }

    /// <summary>
    /// A pool of rot on the path where a flask shattered: it spreads out, bubbles and eats at everything in it (three
    /// ticks over 2.4 s), then soaks away. It lies just over the path, so the grass hides whatever spills off it.
    /// </summary>
    internal sealed class RotPool : MonoBehaviour
    {
        private static Mesh mesh;
        private RotWeapon owner;
        private float radius, life, tick;
        private int ticks;
        private Material mat;
        private ParticleSystem bubbles;
        private const float Duration = 2.4f, Spread = 0.3f, SoakAway = 0.6f;

        public static void Spawn(RotWeapon owner, Vector3 at, float radius)
        {
            if (mesh == null) mesh = BuildMesh();
            var go = new GameObject("TR_RotPool");
            go.transform.position = at + Vector3.up * 0.03f;
            var p = go.AddComponent<RotPool>();
            p.owner = owner;
            p.radius = radius;
            p.tick = 0.05f;
            // Alpha-blended, not additive: added onto the path, dark red would wash out.
            GameObject pool = Ascensions.Phase3.AccelFx.MeshObject("Pool", go.transform, mesh, out p.mat);
            pool.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            p.bubbles = SoulFx.Particles("Bubbles", go.transform, BloodFx.Blood, true);
            var main = p.bubbles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.07f, 0.1f, 0.95f), new Color(0.72f, 0.3f, 0.22f, 0.9f));
            main.gravityModifier = -0.05f;
            var shape = p.bubbles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.85f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var size = p.bubbles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.3f));
            var em = p.bubbles.emission;
            em.rateOverTime = 40f * radius;
            p.bubbles.Play();
            p.Shape(0f);
            Shards(at + Vector3.up * 0.25f);
            BloodFx.Splash(at + Vector3.up * 0.2f, 1.4f);
            SoundLibrary.Play(BloodWeapon.SoundShatter, at, 0.8f, 0.15f, 4);
            SoundLibrary.Play(BloodWeapon.SoundRot, at, 1f, 0.1f, 3);
        }

        private static readonly Color[] Glass = { new Color(0.85f, 0.92f, 0.95f), new Color(0.72f, 0.84f, 0.9f), new Color(0.94f, 0.98f, 1f) },
                                        Metal = { new Color(0.24f, 0.24f, 0.26f), new Color(0.36f, 0.35f, 0.38f), new Color(0.59f, 0.44f, 0.2f), new Color(0.41f, 0.29f, 0.13f) };

        /// <summary>
        /// The vial bursting: thin glass shards (flat, tumbling, glinting), chunks of its iron caps and brass rims, and
        /// drops of the blood inside.
        /// </summary>
        private static void Shards(Vector3 at)
        {
            for (int i = 0; i < 14; i++)
            {
                bool glass = i < 9;
                Color c = glass ? Glass[Random.Range(0, Glass.Length)] : Metal[Random.Range(0, Metal.Length)];
                Vector3 size = glass ? new Vector3(Random.Range(0.06f, 0.12f), 0.015f, Random.Range(0.04f, 0.09f))
                                     : Vector3.one * Random.Range(0.045f, 0.08f);
                Vector3 v = Random.insideUnitSphere * 2.2f + Vector3.up * Random.Range(1.2f, 2.6f);
                Shard.Throw(at, size, c, v, Random.Range(0.6f, 0.9f));
            }
            Fx.VoxelBurst(at, new[] { BloodFx.Blood, BloodFx.BloodDark }, 8, 0.06f, 2f, 0.6f, 9.81f);
        }

        private void Shape(float t)
        {
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Spread));
            float soak = Mathf.Clamp01((t - Duration) / SoakAway);
            transform.localScale = new Vector3(radius * (0.35f + 0.65f * grow) * (1f - 0.15f * soak), 1f, radius * (0.35f + 0.65f * grow) * (1f - 0.15f * soak));
            mat.color = new Color(1f, 1f, 1f, 1f - soak);
        }

        private void Update()
        {
            life += Time.deltaTime;
            Shape(life);
            if (life > Duration)
            {
                var em = bubbles.emission;
                em.rateOverTime = 0f;
                if (life > Duration + SoakAway) Destroy(gameObject);
                return;
            }
            if ((tick -= Time.deltaTime) > 0f || ticks >= 3) return;
            tick = 0.8f;
            ticks++;
            owner?.Tick(transform.position, radius);
            SoulFx.GlowBurst(transform.position + Vector3.up * 0.1f, BloodFx.Blood, 5, 0.4f, 0.2f, 0.4f, 0.3f);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }

        /// <summary>
        /// A unit pool: dark rotten blood, darker in the middle, a ragged edge (lobes round the rim), lighter scum along
        /// it and a few blotches.
        /// </summary>
        private static Mesh BuildMesh()
        {
            const int segments = 56, rings = 6;
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            Color deep = new Color(0.22f, 0.02f, 0.04f, 0.97f), body = new Color(0.4f, 0.04f, 0.07f, 0.95f), scum = new Color(0.55f, 0.16f, 0.12f, 0.9f);
            for (int ri = 0; ri <= rings; ri++)
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    float edge = 0.86f + 0.09f * Mathf.Sin(a * 5f + 1.3f) + 0.05f * Mathf.Sin(a * 11f + 0.4f);
                    float r01 = ri / (float)rings, r = r01 * edge;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    Color c = Color.Lerp(deep, body, Mathf.Clamp01(r01 * 1.4f));
                    if (r01 > 0.7f) c = Color.Lerp(c, scum, (r01 - 0.7f) / 0.3f * (0.6f + 0.4f * Mathf.Sin(a * 7f)));
                    if (Mathf.Sin(a * 3f + r01 * 9f) > 0.85f && r01 > 0.2f && r01 < 0.7f) c = Color.Lerp(c, deep, 0.6f);
                    if (ri == rings) c.a = 0f; // a soft edge
                    cols.Add(c);
                }
            Ascensions.Phase3.AccelFx.GridTriangles(tris, rings, segments);
            var m = new Mesh { name = "TR_RotPool" };
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    // ====================================================================== Shredder: Blood Maelstrom

    /// <summary>
    /// Blades of red ice flung out of the spikes without pause, each flying straight out to the edge of its reach and
    /// cutting every monster it passes (each once); the direction turns round and round, so the blades in the air trace
    /// a spiral.
    /// </summary>
    internal sealed class WhirlWeapon : BloodWeapon
    {
        private sealed class Blade
        {
            public Transform T, Art;
            public TrailRenderer Trail;
            public Vector3 Dir, Last;
            public float Travelled;
            public readonly HashSet<Enemy> Cut = new HashSet<Enemy>();
        }

        // Blades in flight, and spare ones to reuse (about 33 leave a second: pooled, not made and destroyed each time).
        private readonly List<Blade> blades = new List<Blade>();
        private readonly Stack<Blade> spare = new Stack<Blade>();
        private float angle, owed, spinning;
        private SoundLoop whirr;
        private const float Speed = 7f, Height = 0.4f, Radius = 0.42f, Start = 0.7f;

        public override void Dispose()
        {
            foreach (Blade b in blades) if (b.T != null) UnityEngine.Object.Destroy(b.T.gameObject);
            foreach (Blade b in spare) if (b.T != null) UnityEngine.Object.Destroy(b.T.gameObject);
            blades.Clear();
            spare.Clear();
            if (whirr != null) UnityEngine.Object.Destroy(whirr.gameObject);
        }

        /// <summary>The blades in flight, and spares (scenarios).</summary>
        public int InFlight => blades.Count;
        public int Spare => spare.Count;

        private Vector3 At(Blade b) =>
            R.Slot + b.Dir * (Start + b.Travelled) + Vector3.up * Mathf.Lerp(0.9f, Height, Mathf.Clamp01(b.Travelled / 1.2f));

        protected override void Idle(float dt, bool combat)
        {
            float turn = (float)BloodRitualLogic.WhirlTurn;
            angle += turn * dt;
            // Blades leave at the attack's rate however long the frame (at 4x speed several a frame), each set back along
            // its flight by how long ago it left, so the spiral stays even.
            spinning -= dt;
            if (combat && spinning > 0f)
            {
                owed += dt;
                float every = (float)D.Interval;
                while (owed >= every)
                {
                    owed -= every;
                    Launch(angle - turn * owed, owed);
                }
            }
            else owed = 0f;

            float reach = (float)D.Range;
            for (int i = blades.Count - 1; i >= 0; i--)
            {
                Blade b = blades[i];
                if (b.T == null) { blades.RemoveAt(i); continue; }
                b.Travelled += Speed * dt;
                Vector3 p = At(b);
                b.T.position = p;
                if (b.Art != null) b.Art.Rotate(Vector3.up, 1300f * dt, Space.Self);
                if (combat)
                    foreach (Enemy e in SegmentQuery.Along(b.Last, p, Radius))
                        if (b.Cut.Add(e)) Cut(e);
                b.Last = p;
                if (b.Travelled + Start < reach) continue;
                if (Random.value < 0.3f) BloodFx.ShardBurst(p, 2, 1f);
                b.T.gameObject.SetActive(false);
                blades.RemoveAt(i);
                spare.Push(b);
            }
            bool on = combat && spinning > 0f;
            if (on && whirr == null) whirr = SoundLoop.Start(SoundSaw, R.transform, 1f, 9.5f); // heard from 9.5 units at full: +5.6 dB from the camera
            if (!on && whirr != null) { UnityEngine.Object.Destroy(whirr.gameObject); whirr = null; }
            if (whirr != null) whirr.transform.position = R.Slot + Vector3.up * 0.8f;
        }

        /// <summary>The blades fly while a monster is in reach (Idle throws them; an attack counts every interval).</summary>
        protected override bool Fire()
        {
            if (InReach().Count == 0) return false;
            spinning = 0.3f;
            return true;
        }

        private void Launch(float degrees, float age)
        {
            float a = degrees * Mathf.Deg2Rad;
            Blade b = spare.Count > 0 ? spare.Pop() : Make();
            b.Dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            b.Travelled = Speed * age;
            b.Cut.Clear();
            b.Last = R.Slot + b.Dir * Start + Vector3.up * 0.9f;
            b.T.position = At(b);
            b.Trail.Clear();
            b.T.gameObject.SetActive(true);
            blades.Add(b);
        }

        private Blade Make()
        {
            var go = new GameObject("TR_BloodWhirl");
            go.transform.SetParent(R.transform, true);
            var b = new Blade { T = go.transform };
            b.Art = BloodFx.Model(ModelWhirl, 0.3f, go.transform).transform;
            b.Art.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            b.Trail = go.AddComponent<TrailRenderer>();
            b.Trail.sharedMaterial = Fx.GlowMaterial;
            b.Trail.time = 0.12f;
            b.Trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(1f, 0f));
            b.Trail.startColor = new Color(BloodFx.Ice.r, BloodFx.Ice.g, BloodFx.Ice.b, 0.6f);
            b.Trail.endColor = new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, 0f);
            b.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return b;
        }

        private void Cut(Enemy e)
        {
            Hit(e);
            if (Random.value < 0.3f) BloodFx.Splash(e.transform.position + Vector3.up * 0.3f, 0.45f);
        }
    }

    /// <summary>Monsters along a segment (for flights that aren't weapons themselves).</summary>
    internal static class SegmentQuery
    {
        public static List<Enemy> Along(Vector3 a, Vector3 b, float radius)
        {
            var result = new List<Enemy>();
            if (SpawnManager.instance == null) return result;
            Vector3 ab = b - a;
            ab.y = 0f;
            float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            foreach (Enemy e in SpawnManager.instance.currentEnemies)
            {
                if (!Combat.IsAlive(e) || WizardSpells.IsGoldified(e)) continue;
                Vector3 ap = e.transform.position - a;
                ap.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
                if ((ap - ab * t).sqrMagnitude <= radius * radius) result.Add(e);
            }
            return result;
        }
    }

    // ====================================================================== Encampment: Blood Thorns

    /// <summary>Thorns of frozen blood planted on the path round it: they erupt under the first monster that steps near.</summary>
    internal sealed class ThornWeapon : BloodWeapon
    {
        private const int MaxThorns = 10;
        private readonly List<ThornMine> thorns = new List<ThornMine>();
        private List<Vector3> spots;
        private float spotsAge;

        public override void Dispose()
        {
            foreach (ThornMine t in thorns) if (t != null) UnityEngine.Object.Destroy(t.gameObject);
            thorns.Clear();
        }

        protected override bool Fire()
        {
            thorns.RemoveAll(t => t == null);
            // Planted all wave long, whether or not a monster is in reach yet.
            if (thorns.Count >= MaxThorns) return false;
            if (spots == null || (spotsAge += (float)D.Interval) > 10f) { spots = PathSpots(); spotsAge = 0f; }
            if (spots.Count == 0) return false;
            Vector3 at = spots[Random.Range(0, spots.Count)] + new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f));
            BloodMissile.Launch(ModelThorn, 0.45f, R.Crown, null, at + Vector3.up * 0.1f, 0.55f + 0.04f * Vector3.Distance(R.Crown, at), 1.5f, 500f,
                                p => thorns.Add(ThornMine.Plant(this, Flat(p))), null, 0.06f);
            return true;
        }

        /// <summary>Points on the path within reach (sampled every half cell along the waypoint segments).</summary>
        private List<Vector3> PathSpots()
        {
            var result = new List<Vector3>();
            float r2 = (float)(D.Range * D.Range);
            foreach (Waypoint w in UnityEngine.Object.FindObjectsOfType<Waypoint>())
            {
                Waypoint n = w.GetNextWaypoint(false);
                if (n == null || n == w) continue;
                Vector3 a = Flat(w.transform.position), b = Flat(n.transform.position);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f));
                for (int i = 0; i <= steps; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)steps);
                    if (Flat(p - R.Slot).sqrMagnitude <= r2 && Flat(p - R.Slot).sqrMagnitude > 2.5f) result.Add(p);
                }
            }
            return result;
        }

        internal void Erupt(Vector3 at)
        {
            HitAll(at, (float)D.Area);
            BloodFx.Eruption(at, (float)D.Area * 0.75f, 7, 0.55f, 0.25f);
            SoundLibrary.Play(SoundErupt, at, 1f, 0.12f, 4);
        }
    }

    internal sealed class ThornMine : MonoBehaviour
    {
        private ThornWeapon owner;
        private MeshRenderer glow;
        private float armed, phase;

        public static ThornMine Plant(ThornWeapon owner, Vector3 at)
        {
            var go = new GameObject("TR_BloodThorn");
            go.transform.position = at;
            var m = go.AddComponent<ThornMine>();
            m.owner = owner;
            m.phase = Random.value * 6f;
            GameObject art = BloodFx.Model(BloodWeapon.ModelThorn, 0.45f, go.transform);
            art.transform.localPosition = Vector3.up * 0.12f;
            art.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            m.glow = SoulFx.QuadObject("Glow", go.transform, SoulFx.FlatQuad, SoulFx.SoftGlow, BloodFx.Blood, 0.7f);
            m.glow.transform.localPosition = Vector3.up * 0.04f;
            BloodFx.ShardBurst(at + Vector3.up * 0.1f, 4, 1f);
            SoundLibrary.Play(BloodWeapon.SoundThornLand, at, 0.4f, 0.08f, 3);
            return m;
        }

        private void Update()
        {
            armed += Time.deltaTime;
            SoulFx.SetColor(glow, new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, 0.35f + 0.2f * Mathf.Sin(Time.time * 4f + phase)));
            if (armed < 0.3f) return;
            foreach (Enemy e in Combat.EnemiesInRadius(transform.position, 0.5f))
            {
                if (!Combat.IsAlive(e)) continue;
                owner?.Erupt(transform.position);
                Destroy(gameObject);
                return;
            }
        }
    }

    // ====================================================================== Vampire Lair: Sanguine Feast

    /// <summary>Tendrils that reach out to up to five monsters and drain their blood back into the spikes.</summary>
    internal sealed class FeastWeapon : BloodWeapon
    {
        protected override bool Fire()
        {
            List<Enemy> reach = InReach();
            if (reach.Count == 0) return false;
            reach.Sort((a, b) => Flat(a.transform.position - R.Slot).sqrMagnitude.CompareTo(Flat(b.transform.position - R.Slot).sqrMagnitude));
            int n = Mathf.Min((int)D.Targets, reach.Count);
            for (int i = 0; i < n; i++) Tendril.Reach(this, R, reach[i], i * 0.06f);
            SoundLibrary.Play(SoundDrain, R.Slot + Vector3.up * 0.5f, 1f, 0.1f, 3);
            return true;
        }

        internal void Drain(Enemy e) => Hit(e);
    }

    internal sealed class Tendril : MonoBehaviour
    {
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        private FeastWeapon owner;
        private BloodRitual ritual;
        private Enemy target;
        private LineRenderer line;
        private float time, delay, seed;
        private bool drained;
        private Vector3 lastTip;
        private const int Points = 18;
        private const float Grow = 0.18f, Hold = 0.55f, Shrink = 0.2f;

        public static void Reach(FeastWeapon owner, BloodRitual ritual, Enemy target, float delay)
        {
            var go = new GameObject("TR_BloodTendril");
            var t = go.AddComponent<Tendril>();
            t.owner = owner; t.ritual = ritual; t.target = target; t.delay = delay; t.seed = Random.Range(0f, 10f);
            t.line = BloodFx.Line("Line", go.transform, BloodFx.Blood, 0.08f, Points);
            t.line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.14f), new Keyframe(1f, 0.04f));
            t.lastTip = target.transform.position;
        }

        private void Update()
        {
            time += Time.deltaTime;
            float t = time - delay;
            if (t < 0f) { line.enabled = false; return; }
            line.enabled = true;
            if (target != null && Combat.IsAlive(target)) lastTip = target.transform.position + Vector3.up * 0.3f;
            Vector3 root = ritual.Slot + Flat(lastTip - ritual.Slot).normalized * 0.9f + Vector3.up * 0.15f;
            float reach = t < Grow ? t / Grow : t < Grow + Hold ? 1f : 1f - (t - Grow - Hold) / Shrink;
            if (reach <= 0f) { Destroy(gameObject); return; }
            Vector3 side = Vector3.Cross(Flat(lastTip - root).normalized, Vector3.up);
            for (int i = 0; i < Points; i++)
            {
                float u = i / (Points - 1f) * reach;
                Vector3 p = Vector3.Lerp(root, lastTip, u);
                p += Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.45f;
                p += side * Mathf.Sin(u * 9f + Time.time * 8f + seed) * 0.09f * Mathf.Sin(u * Mathf.PI);
                line.SetPosition(i, p);
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f + seed);
            line.startColor = Color.Lerp(BloodFx.BloodDark, BloodFx.Blood, pulse);
            line.endColor = Color.Lerp(BloodFx.Blood, BloodFx.BloodLight, pulse);
            if (!drained && t >= Grow + Hold * 0.8f)
            {
                drained = true;
                if (target != null && Combat.IsAlive(target))
                {
                    owner?.Drain(target);
                    BloodFx.Splash(lastTip, 0.6f);
                    BloodFx.Wisp(lastTip, ritual.Slot + Vector3.up * ritual.TowerHeight * 0.5f, null);
                }
            }
        }
    }

    // ====================================================================== Cannon: Blood Boulder

    /// <summary>A boulder of frozen blood dropped on the path that rolls back up it, crushing everything in its way.</summary>
    internal sealed class BoulderWeapon : BloodWeapon
    {
        protected override bool Fire()
        {
            Enemy target = Furthest(InReach());
            if (target == null) return false;
            List<Vector3> route = BackUpThePath(target, (float)(D.Range * BloodRitualLogic.RunLength));
            Vector3 start = route[0];
            BloodMissile.Launch(ModelBoulder, 0.55f, R.Crown, null, start + Vector3.up * 0.35f, 0.45f, 1.2f, 200f, p =>
            {
                BloodFx.ShardBurst(p, 8, 2f);
                GroundFlash.Spawn(start, BloodFx.Blood, 1.4f, 0.3f);
                BoulderRoll.Launch(this, route);
            }, null, 0.18f);
            return true;
        }

        internal void Crush(Enemy e)
        {
            Hit(e);
            BloodFx.Splash(e.transform.position + Vector3.up * 0.3f, 0.8f);
        }
    }

    internal sealed class BoulderRoll : MonoBehaviour
    {
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        private BoulderWeapon owner;
        private List<Vector3> pts;
        private float travelled, total;
        private readonly HashSet<Enemy> crushed = new HashSet<Enemy>();
        private Transform art;
        private SoundLoop rumble;
        private const float Speed = 4.2f, Radius = 0.35f;

        public static void Launch(BoulderWeapon owner, List<Vector3> route)
        {
            var go = new GameObject("TR_BloodBoulder");
            var b = go.AddComponent<BoulderRoll>();
            b.owner = owner;
            b.pts = route;
            for (int i = 1; i < route.Count; i++) b.total += Vector3.Distance(route[i - 1], route[i]);
            go.transform.position = route[0] + Vector3.up * Radius;
            b.art = BloodFx.Model(BloodWeapon.ModelBoulder, 0.55f, go.transform).transform;
            b.rumble = SoundLoop.Start(BloodWeapon.SoundRoll, go.transform, 0.6f, 4f);
        }

        private void Update()
        {
            float step = Speed * Time.deltaTime;
            travelled += step;
            Vector3 before = transform.position;
            float d = Mathf.Min(travelled, total);
            Vector3 p = pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector3.Distance(pts[i - 1], pts[i]);
                if (d <= seg) { p = Vector3.Lerp(pts[i - 1], pts[i], seg > 0f ? d / seg : 1f); break; }
                d -= seg;
                p = pts[i];
            }
            transform.position = p + Vector3.up * Radius;
            Vector3 v = Flat(transform.position - before);
            if (v.sqrMagnitude > 1e-6f && art != null)
                art.Rotate(Vector3.Cross(Vector3.up, v.normalized), v.magnitude / Radius * Mathf.Rad2Deg, Space.World);
            if (Random.value < 0.25f) Fx.VoxelBurst(transform.position - Vector3.up * Radius, BloodFx.Shards, 2, 0.05f, 0.8f, 0.4f, 9.81f);
            foreach (Enemy e in SegmentQuery.Along(before, transform.position, 0.7f))
                if (crushed.Add(e)) owner?.Crush(e);
            if (travelled < total) return;
            BloodFx.Eruption(transform.position - Vector3.up * Radius, 0.7f, 6, 0.5f, 0.25f);
            SoundLibrary.Play(BloodWeapon.SoundRockBurst, transform.position, 0.6f, 0.06f, 3);
            if (rumble != null) Destroy(rumble.gameObject);
            Destroy(gameObject);
        }
    }

    // ====================================================================== Monument: Blood Blade

    /// <summary>A giant sword of frozen blood falls point first on the monster furthest along and cracks the ground round it.</summary>
    internal sealed class BladeWeapon : BloodWeapon
    {
        protected override bool Fire()
        {
            Enemy target = Furthest(InReach());
            if (target == null) return false;
            Vector3 at = Flat(Ahead(target, 0.55f));
            Faller.Drop(ModelBlade, 0.55f, at, 4.2f, 0.42f, () => Impact(at), stay: 0.45f, sink: 0.35f, flash: true);
            SoundLibrary.Play(SoundBlade, at, 1f, 0.08f, 3);
            return true;
        }

        private void Impact(Vector3 at)
        {
            HitAll(at, (float)D.Area);
            BloodFx.Eruption(at, (float)D.Area * 0.9f, 9, 0.45f, 0.3f);
            GroundFlash.Spawn(at, BloodFx.BloodLight, (float)D.Area * 2.6f, 0.45f);
        }
    }

    // ====================================================================== Obelisk: Blood Moon

    /// <summary>
    /// The pillars take turns: the flame on each charges and beams onto the toughest monster in reach, bursting round it.
    /// Every fifth shot all four beam into the crystal at the centre instead, and a mega beam leaves the crystal at once,
    /// twice as hard and bursting twice as wide. A red moon over the spikes fills as the mega beam draws near.
    /// </summary>
    internal sealed class MoonWeapon : BloodWeapon
    {
        private Transform moon;
        private MeshRenderer halo, core;
        private ParticleSystem gather;
        private readonly MeshRenderer[] flames = new MeshRenderer[4];
        private readonly ParticleSystem[] gathers = new ParticleSystem[4];
        private float charge;
        private int shots, turn;
        private float megaIn = -1f;
        private Enemy megaTarget;

        /// <summary>Mega beams fired so far (scenarios).</summary>
        public int Megas { get; private set; }

        private Vector3 MoonAt => R.Crown + Vector3.up * 1.3f;

        /// <summary>The sound of a shot of the cycle (0-4): a rung of the pitch ladder, each its own file of the same length.</summary>
        private static string MoonRung(int shot) => $"{SoundMoon}_rung_{shot + 1}";
        private bool MegaNext => shots % BloodRitualLogic.MoonMegaEvery == BloodRitualLogic.MoonMegaEvery - 1;

        protected override void Init()
        {
            moon = new GameObject("TR_BloodMoon").transform;
            moon.SetParent(R.transform, true);
            moon.position = MoonAt;
            halo = SoulFx.GlowBillboard("Halo", moon, BloodFx.Blood, 0.6f);
            core = SoulFx.GlowBillboard("Core", moon, BloodFx.BloodLight, 0.24f);
            gather = Gather("Gather", moon, 0.9f);
            for (int i = 0; i < flames.Length; i++)
            {
                flames[i] = SoulFx.GlowBillboard("TR_MoonCharge" + i, R.transform, BloodFx.BloodLight, 0.3f);
                flames[i].transform.position = R.PillarFlame(i);
                gathers[i] = Gather("TR_MoonGather" + i, R.transform, 0.45f);
                gathers[i].transform.position = R.PillarFlame(i);
            }
        }

        /// <summary>Small orbs drawn in to a point from a sphere round it (a charge gathering).</summary>
        private static ParticleSystem Gather(string name, Transform parent, float radius)
        {
            ParticleSystem g = SoulFx.Particles(name, parent, BloodFx.BloodLight, false);
            var main = g.main;
            main.startLifetime = 0.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(-radius / 0.6f * 1.1f, -radius / 0.6f * 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            var shape = g.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            var em = g.emission;
            em.rateOverTime = 0f;
            g.Play();
            return g;
        }

        public override void Dispose()
        {
            if (moon != null) UnityEngine.Object.Destroy(moon.gameObject);
            foreach (MeshRenderer f in flames) if (f != null) UnityEngine.Object.Destroy(f.gameObject);
            foreach (ParticleSystem g in gathers) if (g != null) UnityEngine.Object.Destroy(g.gameObject);
        }

        protected override void Idle(float dt, bool combat)
        {
            if (moon == null) return;
            charge = combat ? Mathf.Min(1f, charge + dt / (float)D.Interval) : Mathf.MoveTowards(charge, 0f, dt);
            // The moon fills over the cycle towards the mega beam.
            float cycle = combat ? ((shots % BloodRitualLogic.MoonMegaEvery) + (MegaNext ? charge : 0f)) / BloodRitualLogic.MoonMegaEvery : 0.1f;
            moon.position = MoonAt + Vector3.up * 0.06f * Mathf.Sin(Time.time * 1.4f);
            halo.transform.localScale = Vector3.one * (0.45f + 0.8f * cycle);
            core.transform.localScale = Vector3.one * (0.16f + 0.25f * cycle);
            SoulFx.SetColor(halo, new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, 0.3f + 0.5f * cycle));
            SoulFx.SetColor(core, Color.Lerp(BloodFx.BloodLight, Color.white, cycle * 0.5f));
            // The moon gathers only while the mega beam charges (the pillars gather for their own shots).
            var em = gather.emission;
            em.rateOverTime = combat && MegaNext ? 10f + 40f * charge : 0f;
            // The pillar whose turn it is charges (all four before the mega beam).
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                bool charging = combat && (MegaNext || i == turn % flames.Length);
                float c = charging ? charge : 0f;
                flames[i].transform.position = R.PillarFlame(i);
                gathers[i].transform.position = R.PillarFlame(i);
                var ge = gathers[i].emission;
                ge.rateOverTime = charging ? 8f + 45f * c : 0f;
                flames[i].transform.localScale = Vector3.one * (0.2f + 0.45f * c + 0.03f * Mathf.Sin(Time.time * 18f + i));
                SoulFx.SetColor(flames[i], new Color(BloodFx.BloodLight.r, BloodFx.BloodLight.g, BloodFx.BloodLight.b, 0.15f + 0.75f * c));
            }
            if (megaIn >= 0f && (megaIn -= dt) < 0f) Mega();
        }

        protected override bool Fire()
        {
            Enemy target = Toughest(InReach());
            if (target == null) return false;
            if (MegaNext)
            {
                // All four pillars into the crystal; the mega beam leaves it a moment later.
                for (int i = 0; i < 4; i++) Beam(R.PillarFlame(i), R.Crown, 0.12f, 0.12f);
                Bloom.Spawn(R.Crown, BloodFx.BloodLight, 2.2f, 0.2f);
                megaTarget = target;
                megaIn = 0.1f;
            }
            else
            {
                int p = turn++ % 4;
                Vector3 from = R.PillarFlame(p), at = target.transform.position + Vector3.up * 0.3f;
                Beam(from, at, 0.2f, 0.25f);
                Burst(Flat(at) + Vector3.up * target.transform.position.y, at, (float)D.Area, null);
                Bloom.Spawn(from, BloodFx.BloodLight, 1.2f, 0.25f);
                SoundLibrary.Play(MoonRung(shots % BloodRitualLogic.MoonMegaEvery), at, 1f, 0f, 4);
            }
            shots++;
            charge = 0f;
            return true;
        }

        private void Mega()
        {
            Enemy target = megaTarget != null && Valid(megaTarget) ? megaTarget : Toughest(InReach());
            megaTarget = null;
            if (target == null) return;
            Megas++;
            Vector3 from = R.Crown, at = target.transform.position + Vector3.up * 0.3f;
            Beam(from, at, 0.6f, 0.4f);
            Phase1Kit.Bolt(from, at, BloodFx.BloodLight, 0.25f, 0.2f, 8);
            Burst(Flat(at) + Vector3.up * target.transform.position.y, at, (float)D.Second.Area, D.Second);
            Bloom.Spawn(from, Color.white, 1.6f, 0.25f);
            SoundLibrary.PlayLoud(MoonRung(BloodRitualLogic.MoonMegaEvery - 1), at, 1f, 9f);
        }

        private static void Beam(Vector3 from, Vector3 to, float width, float life)
        {
            LineRenderer beam = BloodFx.Line("TR_MoonBeam", null, BloodFx.BloodLight, width, 2);
            beam.SetPosition(0, from);
            beam.SetPosition(1, to);
            beam.gameObject.AddComponent<BeamFade>().Life = life;
            Phase1Kit.Bolt(from, to, Color.white, width * 0.25f, life * 0.2f, 5);
        }

        /// <summary>The burst round where a beam lands (with the mega beam's numbers if given).</summary>
        private void Burst(Vector3 ground, Vector3 at, float radius, BloodAttackDef part)
        {
            foreach (Enemy e in Combat.EnemiesInRadius(ground, radius))
                if (Valid(e)) { if (part != null) HitPart(e, part); else Hit(e); }
            Bloom.Spawn(at, BloodFx.BloodLight, radius * 1.1f, 0.4f);
            Bloom.Spawn(at, Color.white, radius * 0.4f, 0.2f);
            GroundFlash.Spawn(ground, BloodFx.Blood, radius * 2.4f, 0.6f);
            ShockRing.Spawn(ground, radius, BloodFx.BloodLight);
            BloodFx.ShardBurst(at, Mathf.RoundToInt(5 * radius), 3f);
        }
    }

    /// <summary>A beam that thins out and fades.</summary>
    internal sealed class BeamFade : MonoBehaviour
    {
        public float Life = 0.3f;
        private float time, width;
        private LineRenderer line;

        private void Start() { line = GetComponent<LineRenderer>(); width = line.startWidth; }

        private void Update()
        {
            time += Time.deltaTime;
            float t = time / Life;
            if (t >= 1f) { Destroy(gameObject); return; }
            line.startWidth = line.endWidth = width * (1f - t);
            Color c = line.startColor;
            c.a = 1f - t;
            line.startColor = line.endColor = c;
        }
    }

    /// <summary>A ring of light running over the ground (a nova's edge).</summary>
    internal sealed class ShockRing : MonoBehaviour
    {
        private static Mesh mesh;
        private Material mat;
        private float time, radius;
        private Color color;

        public static void Spawn(Vector3 at, float radius, Color c)
        {
            if (mesh == null) mesh = Ascensions.Phase3.AccelFx.Disc(0.85f, 1f, 64, 2, (r, a) => Color.white * (1f - Mathf.Abs(r - 0.5f) * 2f));
            var go = Ascensions.Phase3.AccelFx.MeshObject("ShockRing", null, mesh, out Material m, additive: true);
            go.transform.position = at + Vector3.up * 0.08f;
            var s = go.AddComponent<ShockRing>();
            s.mat = m; s.radius = radius; s.color = c;
        }

        private void Update()
        {
            time += Time.deltaTime;
            float t = time / 0.45f;
            if (t >= 1f) { Destroy(gameObject); return; }
            transform.localScale = Vector3.one * radius * (0.2f + 0.9f * Mathf.Sqrt(t));
            mat.color = color * (1f - t);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    // ====================================================================== Radar: Blood Ravens

    /// <summary>
    /// Three ravens of red ice always on the wing: during a wave each one hunts a monster in reach, swoops low through it
    /// and on, piercing every monster on its line (once per swoop), climbs, turns and picks the next; between waves they
    /// circle over the spikes.
    /// </summary>
    internal sealed class RavenWeapon : BloodWeapon
    {
        private const int Count = 3;
        private readonly List<Raven> ravens = new List<Raven>();

        /// <summary>A wave is on: the ravens hunt.</summary>
        internal bool Hunting { get; private set; }
        internal float Reach => (float)D.Range;
        internal BloodRitual Ritual => R;

        protected override void Init()
        {
            for (int i = 0; i < Count; i++) ravens.Add(Raven.Make(this, R, i * Mathf.PI * 2f / Count));
        }

        public override void Dispose()
        {
            foreach (Raven r in ravens) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            ravens.Clear();
        }

        protected override void Idle(float dt, bool combat) => Hunting = combat;

        /// <summary>The ravens strike on their own; an attack counts while they have prey.</summary>
        protected override bool Fire() => InReach().Count > 0;

        /// <summary>
        /// Prey for a raven: a monster in reach the others aren't after (if there are enough), mostly the one furthest
        /// along, sometimes any; null if there is none.
        /// </summary>
        internal Enemy Prey(Raven self)
        {
            List<Enemy> reach = InReach();
            if (reach.Count == 0) return null;
            var taken = new HashSet<Enemy>();
            foreach (Raven r in ravens) if (r != null && r != self && r.Target != null) taken.Add(r.Target);
            if (reach.Count > taken.Count) reach.RemoveAll(taken.Contains);
            return Random.value < 0.6f ? Furthest(reach) : reach[Random.Range(0, reach.Count)];
        }

        internal void Strike(Enemy e) => Hit(e);
    }

    internal sealed class Raven : MonoBehaviour
    {
        private const float Scale = 0.4f, Speed = 7.5f, CircleSpeed = 3.2f, TurnRate = 280f;
        private RavenWeapon owner;
        private BloodRitual ritual;
        private Transform wingL, wingR;
        private ParticleSystem drops;
        private float angle, flap, chase, overshoot, cry;
        private Vector3 heading = Vector3.forward, last;
        private float closest = float.MaxValue;
        private readonly HashSet<Enemy> struck = new HashSet<Enemy>();

        /// <summary>The monster it is after (null while circling or climbing out of a swoop).</summary>
        public Enemy Target { get; private set; }

        public static Raven Make(RavenWeapon owner, BloodRitual ritual, float angle)
        {
            var go = new GameObject("TR_BloodRaven");
            go.transform.SetParent(ritual.transform, true);
            var r = go.AddComponent<Raven>();
            r.owner = owner; r.ritual = ritual; r.angle = angle;
            BloodFx.Model(BloodWeapon.ModelRaven, Scale, go.transform);
            r.wingL = Wing(go.transform, -1f);
            r.wingR = Wing(go.transform, 1f);
            go.transform.position = r.last = r.CirclePoint();
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Fx.GlowMaterial;
            trail.time = 0.4f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(BloodFx.BloodLight, 0f), new GradientColorKey(BloodFx.Blood, 1f) },
                      new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Drops of blood and flakes of red ice shed as it flies.
            r.drops = SoulFx.Particles("Drops", go.transform, BloodFx.Blood, true);
            var main = r.drops.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            main.startColor = new ParticleSystem.MinMaxGradient(BloodFx.Blood, BloodFx.Ice);
            main.gravityModifier = 0.5f;
            var shape = r.drops.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;
            var em = r.drops.emission;
            em.rateOverTime = 28f;
            r.drops.Play();
            return r;
        }

        /// <summary>A wing on a hinge at the body's side (the model is the left wing; the right one is mirrored).</summary>
        private static Transform Wing(Transform parent, float side)
        {
            float v = 0.1f * Scale; // world units per voxel
            var hinge = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            hinge.SetParent(parent, false);
            hinge.localPosition = new Vector3(side * 1.8f * v, 0.8f * v, 0.4f * v);
            GameObject w = BloodFx.Model(BloodWeapon.ModelWing, Scale, hinge);
            w.transform.localPosition = new Vector3(side * 6f * v, 0f, 0f);
            w.transform.localScale = new Vector3(-side, 1f, 1f);
            return hinge;
        }

        private Vector3 CirclePoint() =>
            ritual.Slot + new Vector3(Mathf.Cos(angle) * 2.1f, 2.4f + 0.25f * Mathf.Sin(angle * 2f), Mathf.Sin(angle) * 2.1f);

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || ritual == null) return;
            Vector3 pos = transform.position;
            bool hunting = owner != null && owner.Hunting;
            cry -= dt;

            // Pick prey, lose it, or swoop past it.
            if (hunting && overshoot <= 0f && (Target == null || !Combat.IsAlive(Target) || chase > 3f ||
                                               Flat(Target.transform.position - ritual.Slot).magnitude > owner.Reach + 1f))
                NewTarget();
            if (!hunting) Target = null;

            Vector3 goal;
            float speed;
            float ground = Target != null ? Target.transform.position.y : ritual.Slot.y;
            if (overshoot > 0f)
            {
                overshoot -= dt;
                goal = pos + Flat(heading).normalized * 3f;
                goal.y = ground + 1.4f;
                speed = Speed;
            }
            else if (Target != null)
            {
                chase += dt;
                goal = Target.transform.position + Vector3.up * 0.35f;
                speed = Speed;
                float d = Flat(goal - pos).magnitude;
                // Past it: the swoop goes on a little, then climbs and turns.
                if (d < 0.45f || d > closest + 0.15f && closest < 1.2f)
                {
                    overshoot = 0.45f;
                    Target = null;
                }
                closest = Mathf.Min(closest, d);
            }
            else
            {
                angle += dt * 0.9f;
                goal = CirclePoint();
                speed = CircleSpeed;
            }
            // Never far from home.
            if (Flat(pos - ritual.Slot).magnitude > owner.Reach + 2.5f) goal = ritual.Slot + Vector3.up * 2f;

            Vector3 want = goal - pos;
            if (want.sqrMagnitude > 1e-4f)
                heading = Vector3.RotateTowards(heading, want.normalized, TurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
            pos += heading * speed * dt;
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(heading, Vector3.up);

            // Low over the ground it pierces everything on its line, each monster once a swoop.
            if (hunting && pos.y - ground < 0.9f)
                foreach (Enemy e in SegmentQuery.Along(last, pos, 0.42f))
                {
                    if (!struck.Add(e)) continue;
                    owner?.Strike(e);
                    BloodFx.Splash(e.transform.position + Vector3.up * 0.3f, 0.5f);
                    if (cry <= 0f)
                    {
                        cry = 0.8f;
                        SoundLibrary.Play(BloodWeapon.SoundRaven, pos, 1f, 0.12f, 3);
                    }
                }
            last = pos;

            // Wings: folded back in a dive, hard beats climbing, steady flaps circling.
            bool diving = Target != null && heading.y < -0.15f;
            float rate = diving ? 2f : overshoot > 0f ? 15f : 8f;
            flap += dt * rate;
            float a = diving ? 60f : 32f * Mathf.Sin(flap);
            if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, a);
            if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
        }

        private void NewTarget()
        {
            Target = owner?.Prey(this);
            chase = 0f;
            closest = float.MaxValue;
            struck.Clear();
        }
    }

    // ====================================================================== Particle Cannon: Blood Judgement

    /// <summary>
    /// A great sigil rises over the ritual, glides out over the monster with the most health, armor and shield left
    /// (reach 20), follows it, lights up and calls down a huge bolt of red lightning: a massive hit on the monster and a
    /// strong one on everything round it, the blast's edge marked by a ring of sparks and spikes.
    /// </summary>
    internal sealed class JudgementWeapon : BloodWeapon
    {
        private enum Phase { None, Rising, Gliding, Lighting }

        private const float CircleRadius = 1.5f, CircleHeight = 3.2f, RiseTime = 0.35f, LightTime = 0.45f;
        private MagicCircle circle;
        private Phase phase;
        private Enemy target;
        private float time, glideTime;
        private Vector3 glideFrom;
        private SoundLoop hum;

        private Vector3 Above(Enemy e) => new Vector3(e.transform.position.x, e.transform.position.y + CircleHeight, e.transform.position.z);

        public override void Dispose()
        {
            if (circle != null) UnityEngine.Object.Destroy(circle.gameObject);
            if (hum != null) UnityEngine.Object.Destroy(hum.gameObject);
        }

        protected override bool Fire()
        {
            if (phase != Phase.None) return true;
            target = Toughest(InReach());
            if (target == null) return false;
            if (circle != null) UnityEngine.Object.Destroy(circle.gameObject);
            circle = MagicCircle.Make(R.Crown + Vector3.up * 1.2f, CircleRadius, BloodFx.Blood, 40f);
            circle.Fade(true);
            phase = Phase.Rising;
            time = 0f;
            Bloom.Spawn(R.Crown, BloodFx.BloodLight, 1.8f, 0.3f);
            if (hum == null) hum = SoundLoop.Start(SoundRay, circle.transform, 1f, 6f);
            return true;
        }

        protected override void Idle(float dt, bool combat)
        {
            if (phase == Phase.None) return;
            if (circle == null) { End(); return; }
            time += dt;
            // Its prey gone: the next toughest, or it fades away.
            if (target == null || !Valid(target) || Flat(target.transform.position - R.Slot).magnitude > D.Range + 1f)
            {
                target = combat ? Toughest(InReach()) : null;
                if (target == null) { End(); return; }
                if (phase == Phase.Lighting) { phase = Phase.Gliding; StartGlide(); }
            }
            Vector3 p;
            switch (phase)
            {
                case Phase.Rising:
                    p = R.Crown + Vector3.up * Mathf.Lerp(1.2f, CircleHeight - 0.3f, Mathf.SmoothStep(0f, 1f, time / RiseTime));
                    circle.transform.position = p;
                    if (time >= RiseTime) { phase = Phase.Gliding; StartGlide(); }
                    break;
                case Phase.Gliding:
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / glideTime));
                    circle.transform.position = Vector3.Lerp(glideFrom, Above(target), t);
                    if (t >= 1f) { phase = Phase.Lighting; time = 0f; }
                    break;
                case Phase.Lighting:
                    circle.transform.position = Above(target);
                    float l = Mathf.Clamp01(time / LightTime);
                    circle.Tint = Color.Lerp(BloodFx.Blood, new Color(1f, 0.75f, 0.75f), l);
                    circle.Spin = 40f + 400f * l;
                    if (Random.value < 0.5f)
                    {
                        Vector2 d = Random.insideUnitCircle.normalized * CircleRadius * 0.9f;
                        Phase1Kit.Bolt(circle.transform.position + new Vector3(d.x, 0f, d.y), circle.transform.position, BloodFx.BloodLight, 0.03f, 0.08f, 4);
                    }
                    if (time >= LightTime) Strike();
                    break;
            }
            if (hum != null)
            {
                hum.transform.position = circle != null ? circle.transform.position : R.Crown;
                hum.Pitch = phase == Phase.Lighting ? 0.9f + 0.6f * Mathf.Clamp01(time / LightTime) : 0.85f;
            }
        }

        private void StartGlide()
        {
            glideFrom = circle.transform.position;
            glideTime = Mathf.Clamp(Vector3.Distance(glideFrom, Above(target)) / 16f, 0.3f, 1.1f);
            time = 0f;
        }

        private void End()
        {
            if (circle != null) circle.Fade(false);
            circle = null;
            phase = Phase.None;
            target = null;
            if (hum != null) { UnityEngine.Object.Destroy(hum.gameObject); hum = null; }
        }

        /// <summary>The bolt: a massive hit on its prey, a strong one on everything within the blast.</summary>
        private void Strike()
        {
            Vector3 from = circle.transform.position, to = target.transform.position + Vector3.up * 0.3f;
            Vector3 ground = new Vector3(to.x, target.transform.position.y, to.z);
            float area = (float)D.Area;
            Phase1Kit.Bolt(from, to, BloodFx.Blood, 0.9f, 0.3f, 10);
            Phase1Kit.Bolt(from, to, BloodFx.BloodLight, 0.42f, 0.4f, 12);
            Phase1Kit.Bolt(from, to, Color.white, 0.16f, 0.4f, 12);
            // Forks running out to the blast's edge, sparks and spikes along it: how far it reaches.
            for (int i = 0; i < 6; i++)
            {
                float a = (i + Random.value * 0.5f) * Mathf.PI * 2f / 6f;
                Vector3 edge = ground + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * area;
                Phase1Kit.Bolt(to, edge + Vector3.up * 0.05f, BloodFx.BloodLight, 0.08f, 0.25f, 7);
            }
            for (int i = 0; i < 28; i++)
            {
                float a = i * Mathf.PI * 2f / 28f;
                Vector3 edge = ground + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * area;
                Fx.Burst(edge, i % 2 == 0 ? BloodFx.BloodLight : BloodFx.Blood, 3, 0.06f, 1.6f);
            }
            BloodFx.Eruption(ground, area * 0.95f, 16, 0.9f, 0.3f);
            ShockRing.Spawn(ground, area, BloodFx.BloodLight);
            ShockRing.Spawn(ground, area * 0.6f, Color.white);
            GroundFlash.Spawn(ground, BloodFx.BloodLight, area * 2.3f, 0.6f);
            Bloom.Spawn(to, BloodFx.BloodLight, 5f, 0.5f);
            Bloom.Spawn(to, Color.white, 2f, 0.25f);
            Bloom.Spawn(from, BloodFx.BloodLight, 2.6f, 0.3f);
            XRayFlash.Flash(target, 0.15f);
            HitPart(target, D.Second);
            HitAll(ground, area);
            BloodFx.ShardBurst(to, 16, 3.4f);
            SoundLibrary.PlayLoud(SoundStrike, to, 1f, 12f);
            SoundLibrary.PlayLoud(SoundErupt, ground, 0.6f, 8f);
            End();
        }
    }

    // ====================================================================== shared pieces

    /// <summary>A model falling straight down onto a point (icicles, the sword), point first, with a glow; it may stay a moment and sink.</summary>
    internal sealed class Faller : MonoBehaviour
    {
        private Vector3 at;
        private float height, duration, time, stay, sink;
        private Action onImpact;
        private bool landed;
        private Transform art;

        public static void Drop(string model, float scale, Vector3 at, float height, float duration, Action onImpact, float stay = 0f, float sink = 0f, bool flash = false)
        {
            var go = new GameObject("TR_BloodFaller");
            var f = go.AddComponent<Faller>();
            f.at = at; f.height = height; f.duration = duration; f.onImpact = onImpact; f.stay = stay; f.sink = sink;
            go.transform.position = at + Vector3.up * height;
            f.art = BloodFx.Model(model, scale, go.transform).transform;
            f.art.localRotation = Quaternion.Euler(90f, 0f, 0f); // the model's nose (+z) points down
            Bounds b = Bounds(f.art.gameObject);
            f.art.localPosition = Vector3.up * (go.transform.position.y - b.min.y); // the tip at the object's origin
            if (flash) Bloom.Spawn(go.transform.position, BloodFx.BloodLight, 1.6f, 0.3f);
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Fx.GlowMaterial;
            trail.time = 0.12f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(1f, 0f));
            trail.startColor = BloodFx.Ice;
            trail.endColor = new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Bounds Bounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private void Update()
        {
            time += Time.deltaTime;
            if (!landed)
            {
                float t = Mathf.Clamp01(time / duration);
                transform.position = at + Vector3.up * (height * (1f - t * t));
                if (t < 1f) return;
                landed = true;
                time = 0f;
                try { onImpact?.Invoke(); }
                catch (Exception e) { Plugin.Log.LogError($"Blood weapon failed: {e}"); }
                if (stay <= 0f && sink <= 0f) { BloodFx.ShardBurst(at + Vector3.up * 0.2f, 5, 1.5f); Destroy(gameObject); }
                return;
            }
            if (time < stay) return;
            float s = (time - stay) / Mathf.Max(0.01f, sink);
            transform.position = at + Vector3.down * 0.6f * s;
            if (s < 1f) return;
            BloodFx.ShardBurst(at + Vector3.up * 0.3f, 10, 2f);
            Destroy(gameObject);
        }
    }

    /// <summary>Shatters its object into shards after a moment (a lance stuck in the ground).</summary>
    internal sealed class TimedShatter : MonoBehaviour
    {
        public float Seconds = 0.5f;
        private float time;

        private void Update()
        {
            if ((time += Time.deltaTime) < Seconds) return;
            BloodFx.ShardBurst(transform.position, 8, 1.8f);
            Destroy(gameObject);
        }
    }
}
