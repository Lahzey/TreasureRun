using System.Collections.Generic;
using TreasureRun.Pois;
using UnityEngine;

namespace TreasureRun.Waves
{
    /// <summary>
    /// The bearers' animated models (tools/VoxTool/Recipes/BearerRecipes.cs). Every part of a creature is drawn in the
    /// creature's whole grid, so a part's pivot is its joint in that grid (voxels: x across, y forward, z up) and at rest
    /// the parts line up. The walk follows the distance actually walked (a slowed bearer walks slowly, a stunned one
    /// stands); each creature has its own gait.
    /// </summary>
    internal sealed class BearerRig : MonoBehaviour
    {
        private sealed class Layout
        {
            public string Folder;
            public int SizeX, SizeY;
            public float Scale;
            /// <summary>World units walked per full gait cycle.</summary>
            public float Stride;
        }

        private static readonly Dictionary<BearerKind, Layout> Layouts = new Dictionary<BearerKind, Layout>
        {
            { BearerKind.Architect, new Layout { Folder = "monsters/architect", SizeX = 24, SizeY = 26, Scale = 0.3f, Stride = 0.32f } },
            { BearerKind.TreasureTroll, new Layout { Folder = "monsters/treasure_troll", SizeX = 30, SizeY = 34, Scale = 0.46875f, Stride = 0.7f } },
            { BearerKind.TreasureTurtle, new Layout { Folder = "monsters/treasure_turtle", SizeX = 26, SizeY = 40, Scale = 0.46875f, Stride = 0.5f } },
            { BearerKind.ArcaneThief, new Layout { Folder = "monsters/arcane_thief", SizeX = 38, SizeY = 30, Scale = 0.46875f, Stride = 0.75f } },
        };

        public static Vector3 ColliderSize(BearerKind k)
        {
            switch (k)
            {
                case BearerKind.Architect: return new Vector3(0.55f, 0.6f, 0.55f);
                case BearerKind.TreasureTurtle: return new Vector3(1.1f, 0.9f, 1.4f);
                default: return new Vector3(1f, 1.1f, 1f);
            }
        }

        /// <summary>How far the health bar goes up (the host goblin's sits about a cell above its feet).</summary>
        public static float HealthBarLift(BearerKind k) => k == BearerKind.Architect ? 0.1f : 0.45f;

        public BearerKind Kind { get; private set; }
        public Renderer BodyRenderer { get; private set; }
        private Layout lay;
        private float V => 0.1f * lay.Scale;
        private Transform root, lift;
        private readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        private Vector3 last;
        private float phase, age, stunUntil;
        private ParticleSystem stars;

        /// <summary>The way it walks (its model faces it).</summary>
        public Vector3 Forward => root.forward;

        /// <summary>The world direction the drop falls when it dies.</summary>
        public Vector3 DropDirection
        {
            get
            {
                switch (Kind)
                {
                    case BearerKind.TreasureTroll: return -root.forward;
                    case BearerKind.Architect: return (root.forward - root.right).normalized;
                    case BearerKind.ArcaneThief: return root.forward;
                    default: return root.right;
                }
            }
        }

        /// <summary>A grid point (voxels) in the creature's local space.</summary>
        private Vector3 P(float x, float y, float z) => new Vector3((x - lay.SizeX / 2f) * V, z * V, (y - lay.SizeY / 2f) * V);

        private Transform Add(string name, Vector3 joint, string parent)
        {
            Transform p = parent == null ? lift : parts[parent];
            Vector3 pj = parent == null ? Vector3.zero : parts[parent].GetComponent<Joint>().At;
            Transform t = NestCreature.Part(lay.Folder + "/" + name, joint, p, P(joint.x, joint.y, joint.z) - pj, lay.Scale);
            t.gameObject.AddComponent<Joint>().At = P(joint.x, joint.y, joint.z);
            parts[name] = t;
            return t;
        }

        /// <summary>Where a part's joint is in the creature's local space (to place its children).</summary>
        private sealed class Joint : MonoBehaviour { public Vector3 At; }

        public static BearerRig Build(GameObject go, Transform parent, BearerKind kind, out Transform drop)
        {
            var rig = go.AddComponent<BearerRig>();
            rig.Kind = kind;
            rig.lay = Layouts[kind];
            rig.root = new GameObject("TR_BearerModel").transform;
            rig.root.SetParent(parent, false);
            rig.lift = new GameObject("Lift").transform;
            rig.lift.SetParent(rig.root, false);
            drop = null;
            switch (kind)
            {
                case BearerKind.TreasureTroll:
                    rig.Add("body", new Vector3(15f, 17f, 9f), null);
                    rig.Add("leg_left", new Vector3(11.5f, 17f, 8f), null);
                    rig.Add("leg_right", new Vector3(18.5f, 17f, 8f), null);
                    rig.Add("head", new Vector3(15f, 22f, 20f), "body");
                    rig.Add("arm_left", new Vector3(4.5f, 18f, 19f), "body");
                    rig.Add("arm_right", new Vector3(25.5f, 18f, 19f), "body");
                    rig.Add("club", new Vector3(25.5f, 19.5f, 7.5f), "arm_right");
                    drop = rig.CarriedChest("body", new Vector3(15f, 6f, 9f), 180f);
                    break;
                case BearerKind.TreasureTurtle:
                    rig.Add("body", new Vector3(13f, 20f, 4f), null);
                    rig.Add("head", new Vector3(13f, 31f, 6f), "body");
                    rig.Add("tail", new Vector3(13f, 6f, 4f), "body");
                    rig.Add("leg_fl", new Vector3(5f, 28f, 4f), null);
                    rig.Add("leg_fr", new Vector3(21f, 28f, 4f), null);
                    rig.Add("leg_bl", new Vector3(5f, 12f, 4f), null);
                    rig.Add("leg_br", new Vector3(21f, 12f, 4f), null);
                    drop = rig.CarriedChest("body", new Vector3(13f, 20f, 12f), 90f);
                    break;
                case BearerKind.ArcaneThief:
                    rig.Add("body", new Vector3(19f, 15f, 9.5f), null);
                    rig.Add("leg_left", new Vector3(17.5f, 15f, 9.5f), null);
                    rig.Add("leg_right", new Vector3(21.5f, 15f, 9.5f), null);
                    rig.Add("head", new Vector3(19f, 15f, 19.5f), "body");
                    rig.Add("cape", new Vector3(19f, 12f, 19f), "body");
                    rig.Add("arm_left", new Vector3(13.5f, 15f, 18f), "body");
                    rig.Add("arm_right", new Vector3(24.5f, 15f, 18f), "body");
                    drop = rig.CarriedChest("body", new Vector3(19f, 24f, 8f), 0f); // in front, both hands on it
                    break;
                default:
                    rig.Add("body", new Vector3(11.5f, 12.5f, 4.5f), null);
                    rig.Add("leg_left", new Vector3(10f, 12.5f, 4.5f), null);
                    rig.Add("leg_right", new Vector3(14f, 12.5f, 4.5f), null);
                    rig.Add("head", new Vector3(11.5f, 12.5f, 10.5f), "body");
                    rig.Add("arm_left", new Vector3(7f, 12.5f, 10f), "body");
                    rig.Add("arm_right", new Vector3(17f, 12.5f, 10f), "body");
                    // The blueprint's pivot is the bottom of the roll: where it lies on the ground.
                    drop = rig.Add("blueprint", new Vector3(5.5f, 13f, 6f), "arm_left");
                    break;
            }
            rig.BodyRenderer = rig.parts["body"].GetComponentInChildren<MeshRenderer>();
            rig.last = go.transform.position;
            rig.phase = Random.value;
            rig.Pose();
            return rig;
        }

        /// <summary>
        /// The chest copy on an anchor at the chest's bottom centre (grid point <paramref name="at"/>), turned by
        /// <paramref name="yaw"/> (0: lock forward, long side across), at the prefab's own world scale.
        /// </summary>
        private Transform CarriedChest(string parent, Vector3 at, float yaw)
        {
            Transform p = parts[parent];
            var anchor = new GameObject("TR_ChestAnchor").transform;
            anchor.SetParent(p, false);
            anchor.localPosition = P(at.x, at.y, at.z) - p.GetComponent<Joint>().At;
            anchor.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject copy = BearerCreature.ChestCopy();
            if (copy != null)
            {
                copy.transform.SetParent(anchor, false);
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                Vector3 s = BearerCreature.ChestScale, ls = anchor.lossyScale;
                copy.transform.localScale = new Vector3(s.x / ls.x, s.y / ls.y, s.z / ls.z);
            }
            return anchor;
        }

        public void SetStunned(float seconds)
        {
            stunUntil = Time.time + seconds;
            if (stars == null && parts.TryGetValue("head", out Transform head))
            {
                stars = SoulFx.Particles("TR_StunStars", head, new Color(0.6f, 0.95f, 1f), false);
                stars.transform.localPosition = new Vector3(0f, 0.45f, 0f); // over the hood (the head's pivot is the neck)
                var main = stars.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
                var shape = stars.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.22f;
                shape.rotation = new Vector3(90f, 0f, 0f);
            }
            if (stars != null)
            {
                var em = stars.emission;
                em.rateOverTime = 45f;
                stars.Play();
            }
        }

        private bool Stunned => Time.time < stunUntil;

        private void Update()
        {
            Vector3 p = transform.position;
            Vector3 d = p - last;
            last = p;
            d.y = 0f;
            float moved = Mathf.Min(d.magnitude, 0.5f);
            phase = (phase + moved / lay.Stride) % 1f;
            age += Time.deltaTime;
            if (stars != null && !Stunned && stars.isEmitting) stars.Stop();
            Pose();
        }

        private Quaternion R(float x, float y, float z) => Quaternion.Euler(x, y, z);

        private void Pose()
        {
            const float Tau = Mathf.PI * 2f;
            float s = Mathf.Sin(Tau * phase), c = Mathf.Cos(Tau * phase), s2 = Mathf.Sin(Tau * phase * 2f);
            float breathe = Mathf.Sin(age * 2f);
            switch (Kind)
            {
                case BearerKind.TreasureTroll:
                    // A heavy, rolling stomp: the body sways onto each leg, the arms swing against the legs, the club bobs.
                    parts["leg_left"].localRotation = R(28f * s, 0f, 0f);
                    parts["leg_right"].localRotation = R(-28f * s, 0f, 0f);
                    parts["body"].localRotation = R(4f + 1.5f * breathe, 4f * s, 5f * s);
                    parts["arm_left"].localRotation = R(-24f * s, 0f, -4f);
                    parts["arm_right"].localRotation = R(12f * s - 6f + 3f * breathe, 0f, 4f);
                    parts["head"].localRotation = R(-3f + 3f * Mathf.Sin(age * 1.3f), -3f * s + 6f * Mathf.Sin(age * 0.6f), 0f);
                    parts["club"].localRotation = R(8f * Mathf.Sin(Tau * phase + 1f), 0f, 0f);
                    lift.localPosition = new Vector3(0f, 0.025f * Mathf.Abs(s2), 0f);
                    break;
                case BearerKind.TreasureTurtle:
                    // Slow diagonal paddling; the shell rocks; the head pokes out and draws back.
                    for (int i = 0; i < 4; i++)
                    {
                        string n = i == 0 ? "leg_fl" : i == 1 ? "leg_fr" : i == 2 ? "leg_bl" : "leg_br";
                        bool pairB = i == 1 || i == 2;
                        float ph = Tau * (phase + (pairB ? 0.5f : 0f));
                        float side = i % 2 == 0 ? -1f : 1f;
                        parts[n].localRotation = R(-22f * Mathf.Sin(ph), 0f, side * 14f * Mathf.Max(0f, Mathf.Cos(ph)));
                    }
                    parts["body"].localRotation = R(1.5f * s2, 0f, 2.5f * s);
                    parts["head"].localPosition = parts["head"].GetComponent<Joint>().At - parts["body"].GetComponent<Joint>().At
                                                  + new Vector3(0f, 0.01f * Mathf.Sin(age * 1.7f), 0.04f * (0.5f + 0.5f * Mathf.Sin(age * 0.9f)));
                    parts["head"].localRotation = R(-4f * Mathf.Sin(age * 1.7f), 10f * Mathf.Sin(age * 0.5f), 0f);
                    parts["tail"].localRotation = R(0f, 15f * s, 0f);
                    lift.localPosition = new Vector3(0f, 0.008f * Mathf.Abs(s2), 0f);
                    break;
                case BearerKind.ArcaneThief:
                    if (Stunned)
                    {
                        // Dazed: the run stops, he reels round and round.
                        float w = age * 9f;
                        parts["leg_left"].localRotation = R(6f, 0f, 0f);
                        parts["leg_right"].localRotation = R(-6f, 0f, 0f);
                        parts["body"].localRotation = R(6f * Mathf.Sin(w), 0f, 9f * Mathf.Cos(w));
                        parts["head"].localRotation = R(10f * Mathf.Cos(w * 0.8f), 0f, 12f * Mathf.Sin(w * 0.8f));
                        parts["arm_left"].localRotation = R(0f, 0f, -3f * Mathf.Sin(w));
                        parts["arm_right"].localRotation = R(0f, 0f, 3f * Mathf.Sin(w));
                        parts["cape"].localRotation = R(-4f, 0f, 0f);
                        lift.localPosition = Vector3.zero;
                        break;
                    }
                    // A fast, low run: leaning in, long strides, the free arm pumping, the cape flying.
                    parts["leg_left"].localRotation = R(38f * s, 0f, 0f);
                    parts["leg_right"].localRotation = R(-38f * s, 0f, 0f);
                    parts["body"].localRotation = R(6f, 4f * s, 2f * s);
                    // Both hands on the chest: the arms only rock with his stride.
                    parts["arm_left"].localRotation = R(2f * s2, 0f, 0f);
                    parts["arm_right"].localRotation = R(2f * s2, 0f, 0f);
                    parts["head"].localRotation = R(-8f, -3f * s, 0f);
                    parts["cape"].localRotation = R(-22f - 8f * Mathf.Sin(age * 11f), 0f, 3f * s);
                    lift.localPosition = new Vector3(0f, 0.04f * Mathf.Abs(s2), 0f);
                    break;
                default:
                    // A goblin's busy waddle; the roll stays tucked under the left arm.
                    parts["leg_left"].localRotation = R(32f * s, 0f, 0f);
                    parts["leg_right"].localRotation = R(-32f * s, 0f, 0f);
                    parts["body"].localRotation = R(2f, 0f, 6f * s);
                    parts["arm_left"].localRotation = R(-6f * s, 0f, 0f);
                    parts["arm_right"].localRotation = R(-30f * s, 0f, 0f);
                    parts["head"].localRotation = R(-2f + 4f * Mathf.Sin(age * 2.3f), 8f * Mathf.Sin(age * 0.8f), -4f * s);
                    lift.localPosition = new Vector3(0f, 0.02f * Mathf.Abs(s2), 0f);
                    break;
            }
        }
    }
}
