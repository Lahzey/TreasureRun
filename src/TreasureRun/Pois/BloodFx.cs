using System;
using System.Collections.Generic;
using TreasureRun.Ascensions.Phase1;
using TreasureRun.Core;
using TreasureRun.Voxels;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TreasureRun.Pois
{
    /// <summary>
    /// Effects of the Blood Ritual and its entombed tower (docs/poi-plan.md §10): spikes of frozen blood erupting from the
    /// ground, shards, splashes, blood wisps flying to the ritual, missiles and tendrils.
    /// </summary>
    internal static class BloodFx
    {
        public static readonly Color Blood = new Color(0.78f, 0.06f, 0.1f, 1f), BloodLight = new Color(1f, 0.38f, 0.38f, 1f),
                                     BloodDark = new Color(0.32f, 0.02f, 0.05f, 1f), Ice = new Color(1f, 0.62f, 0.66f, 1f),
                                     Mana = new Color(0.45f, 0.7f, 1f, 1f);
        public static readonly Color[] Shards = { new Color(0.7f, 0.08f, 0.12f), new Color(0.95f, 0.35f, 0.38f), new Color(0.45f, 0.03f, 0.07f), new Color(1f, 0.7f, 0.72f) };

        public const string SpikeLarge = "pois/blood_ritual/spike_large", SpikeMedium = "pois/blood_ritual/spike_medium", SpikeSmall = "pois/blood_ritual/spike_small";
        private static readonly string[] SpikeModels = { SpikeSmall, SpikeMedium, SpikeLarge };
        /// <summary>The spike models' heights in world units (9, 15 and 23 voxels at 0.1).</summary>
        private static readonly float[] SpikeHeights = { 0.9f, 1.5f, 2.3f };

        /// <summary>
        /// A spike of frozen blood bursting out of the ground, <paramref name="height"/> world units tall (the model scaled
        /// evenly, so small spikes are slim): it shoots up (with a little overshoot), stands, then sinks or shatters.
        /// </summary>
        /// <param name="width">The model's width scale (0: at least 0.4, so small spikes don't turn into needles).</param>
        public static GameObject Spike(Vector3 ground, float height, Vector3 lean, float stand, bool shatter, int size = -1, float rise = 0.12f, float width = 0f)
        {
            if (size < 0) size = height < 0.45f ? 0 : height < 0.9f ? 1 : 2;
            size = Mathf.Clamp(size, 0, 2);
            string model = SpikeModels[size];
            float scale = Mathf.Max(0.05f, height / SpikeHeights[size]);
            var holder = new GameObject("TR_BloodSpike");
            holder.transform.position = ground;
            holder.transform.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3.up + lean).normalized) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            GameObject art = VoxelLibrary.Spawn(model, ground, holder.transform.rotation, holder.transform);
            if (art == null)
            {
                art = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(art.GetComponent<Collider>());
                art.transform.SetParent(holder.transform, false);
                art.transform.localScale = new Vector3(0.12f, 1f, 0.12f);
                art.transform.localPosition = Vector3.up * 0.5f;
                art.GetComponent<Renderer>().material.color = Blood;
            }
            var s = holder.AddComponent<SpikeMotion>();
            s.Height = scale;
            s.Width = width > 0f ? width : Mathf.Max(scale, 0.4f);
            s.Rise = rise;
            s.Stand = stand;
            s.Shatter = shatter;
            holder.transform.localScale = new Vector3(s.Width, 0.001f, s.Width);
            return holder;
        }

        /// <summary>
        /// A ring of spikes erupting round a point, outwards from the middle, with shards, a flash and dust;
        /// <paramref name="height"/> is the middle spike's height in world units (the others are shorter).
        /// </summary>
        public static void Eruption(Vector3 centre, float radius, int count, float height, float stand = 0.35f)
        {
            Spike(centre, height, Vector3.zero, stand, true);
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.6f) * Mathf.PI * 2f / count;
                float r = radius * Mathf.Lerp(0.45f, 1f, Random.value);
                Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Spike(centre + off * r, height * Random.Range(0.45f, 0.75f) * (1.1f - 0.4f * r / Mathf.Max(0.1f, radius)), off * Random.Range(0.25f, 0.6f),
                      stand * Random.Range(0.8f, 1.2f), true, -1, 0.1f + 0.05f * r / Mathf.Max(0.1f, radius));
            }
            ShardBurst(centre + Vector3.up * 0.2f, 14 + count, 2.8f);
            GroundFlash.Spawn(centre, Blood, radius * 2.4f, 0.5f);
            Bloom.Spawn(centre + Vector3.up * 0.3f, BloodLight, radius * 1.6f, 0.3f);
        }

        public static void ShardBurst(Vector3 at, int count, float speed) =>
            Fx.VoxelBurst(at, Shards, count, 0.07f, speed, 0.8f, 9.81f);

        /// <summary>A splash of blood: droplets and a red puff.</summary>
        public static void Splash(Vector3 at, float scale = 1f)
        {
            Fx.VoxelBurst(at, new[] { Blood, BloodDark, new Color(0.55f, 0.03f, 0.06f) }, Mathf.RoundToInt(10 * scale), 0.05f * Mathf.Sqrt(scale), 2.2f * scale, 0.6f, 9.81f);
            SoulFx.GlowBurst(at, Blood, Mathf.RoundToInt(6 * scale), 1.2f * scale, 0.18f * scale, 0.4f, 0.2f);
        }

        /// <summary>A blood wisp from a slain monster to the ritual (a kill counted).</summary>
        public static void Wisp(Vector3 from, Vector3 to, Action onArrive)
        {
            var go = new GameObject("TR_BloodWisp");
            go.transform.position = from;
            var w = go.AddComponent<WispFlight>();
            w.From = from;
            w.To = to;
            w.OnArrive = onArrive;
            w.Duration = 0.6f + 0.07f * Vector3.Distance(from, to);
            SoulFx.GlowBillboard("Halo", go.transform, new Color(Blood.r, Blood.g, Blood.b, 0.85f), 0.32f);
            SoulFx.GlowBillboard("Core", go.transform, BloodLight, 0.12f);
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Fx.GlowMaterial;
            trail.time = 0.3f;
            trail.minVertexDistance = 0.04f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(BloodLight, 0f), new GradientColorKey(Blood, 1f) },
                      new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A glowing line that fades (a beam, a tendril's last pulse).</summary>
        public static LineRenderer Line(string name, Transform parent, Color color, float width, int points)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Fx.GlowMaterial;
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.startWidth = lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.startColor = lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        /// <summary>A voxel model, centred on its mesh (projectiles).</summary>
        public static GameObject Model(string name, float scale, Transform parent = null) => Phase1Kit.Model(name, scale, parent);

        /// <summary>Monsters within a horizontal distance of a point.</summary>
        public static List<Enemy> Near(Vector3 at, float radius) => Combat.EnemiesInRadius(at, radius);
    }

    /// <summary>
    /// A magic circle of blood hanging flat in the air (the Blood Volley's sigils): an outer ring, a ring of runes, an inner
    /// ring holding a five-pointed star, a small ring in the middle; it turns slowly, fades in, and fades out when told to
    /// (<see cref="Fade"/>). It may follow a monster.
    /// </summary>
    internal sealed class MagicCircle : MonoBehaviour
    {
        private static Mesh mesh;
        private Material mat;
        private float alpha, wanted = 1f, spin, height, radius, turn;
        private Transform follow;
        private Color color;

        /// <summary>A circle of <paramref name="radius"/> at a point, or <paramref name="height"/> over a monster it follows.</summary>
        public static MagicCircle Make(Vector3 at, float radius, Color color, float spin, Transform follow = null, float height = 0f)
        {
            if (mesh == null) mesh = BuildMesh();
            // Alpha-blended, not additive: added onto green grass, red turns yellow.
            GameObject go = Ascensions.Phase3.AccelFx.MeshObject("BloodSigil", null, mesh, out Material m);
            var c = go.AddComponent<MagicCircle>();
            c.mat = m; c.color = color; c.spin = spin; c.follow = follow; c.height = height; c.radius = radius;
            c.turn = Random.Range(0f, 360f);
            go.transform.position = follow != null ? follow.position + Vector3.up * height : at;
            go.transform.localScale = Vector3.one * radius * 0.6f;
            m.color = Color.clear;
            return c;
        }

        /// <summary>Fades out (and is destroyed), or back in.</summary>
        public void Fade(bool on) => wanted = on ? 1f : 0f;
        public float Alpha => alpha;
        public bool Fading => wanted <= 0f;
        public Transform Following => follow;

        /// <summary>Its colour (e.g. brightening as it charges).</summary>
        public Color Tint { set => color = value; }
        /// <summary>Degrees a second it turns.</summary>
        public float Spin { set => spin = value; }

        /// <summary>Sets the brightness it fades to (1 = full).</summary>
        public void SetLevel(float level) => wanted = Mathf.Clamp01(level);

        private void Update()
        {
            alpha = Mathf.MoveTowards(alpha, wanted, Time.deltaTime * (wanted > alpha ? 6f : 3f));
            if (wanted <= 0f && alpha <= 0f) { Destroy(gameObject); return; }
            if (follow != null) transform.position = follow.position + Vector3.up * height;
            turn += Time.deltaTime * spin;
            transform.rotation = Quaternion.Euler(0f, turn, 0f);
            float pop = 0.6f + 0.4f * Mathf.SmoothStep(0f, 1f, alpha);
            transform.localScale = Vector3.one * radius * pop;
            float flicker = 0.9f + 0.1f * Mathf.Sin(Time.time * 13f + radius * 7f);
            mat.color = new Color(color.r, color.g, color.b, color.a * alpha * flicker);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }

        private static Mesh BuildMesh()
        {
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            void Ring(float inner, float outer, int segments, Func<float, float> bright)
            {
                int start = verts.Count;
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float b = bright(a);
                    verts.Add(d * inner); cols.Add(new Color(1f, 1f, 1f, b));
                    verts.Add(d * outer); cols.Add(new Color(1f, 1f, 1f, b));
                }
                for (int s = 0; s < segments; s++)
                {
                    int i = start + s * 2;
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 3);
                    tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                }
            }
            void Bar(Vector3 a, Vector3 b, float width, float bright)
            {
                Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up) * width * 0.5f;
                int i = verts.Count;
                verts.Add(a - side); verts.Add(a + side); verts.Add(b + side); verts.Add(b - side);
                for (int k = 0; k < 4; k++) cols.Add(new Color(1f, 1f, 1f, bright));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
            Ring(0.94f, 1f, 64, a => 1f);
            // Runes: short dashes of varying brightness between the rings.
            Ring(0.76f, 0.88f, 96, a => { float r = Mathf.Repeat(a * 24f / (Mathf.PI * 2f), 1f); return r < 0.55f ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(a * 37f)) : 0f; });
            Ring(0.66f, 0.7f, 64, a => 0.9f);
            Ring(0.12f, 0.17f, 24, a => 0.8f);
            var star = new Vector3[5];
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.PI / 2f + k * Mathf.PI * 2f / 5f;
                star[k] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.66f;
            }
            for (int k = 0; k < 5; k++) Bar(star[k], star[(k + 2) % 5], 0.045f, 0.85f);
            var m = new Mesh { name = "TR_BloodSigil" };
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>
    /// A shard flung off something breaking (the Blood Rot's vial): a lit box of any shape (a thin pane of glass, a chunk
    /// of iron) tumbling under gravity, bouncing once off the ground, shrinking away at the end.
    /// </summary>
    internal sealed class Shard : MonoBehaviour
    {
        private static Material material;
        private static MaterialPropertyBlock block;
        private Vector3 velocity, spin, size, ground;
        private float life, time;
        private bool bounced;

        public static void Throw(Vector3 at, Vector3 size, Color color, Vector3 velocity, float life)
        {
            if (material == null)
            {
                Shader lit = Shader.Find("Standard");
                material = lit != null ? new Material(lit) { name = "TR_Shard" } : new Material(Fx.GlowMaterial) { name = "TR_Shard" };
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.75f);
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TR_Shard";
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            block ??= new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            go.transform.position = at;
            go.transform.rotation = Random.rotation;
            go.transform.localScale = size;
            var s = go.AddComponent<Shard>();
            s.velocity = velocity; s.size = size; s.life = life; s.ground = at;
            s.spin = Random.insideUnitSphere * 900f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            velocity += Vector3.down * 9.81f * dt;
            Vector3 p = transform.position + velocity * dt;
            float floor = ground.y - 0.2f;
            if (p.y < floor)
            {
                p.y = floor;
                if (bounced) velocity = Vector3.zero;
                else { velocity = new Vector3(velocity.x * 0.4f, -velocity.y * 0.3f, velocity.z * 0.4f); spin *= 0.4f; bounced = true; }
            }
            transform.position = p;
            transform.Rotate(spin * dt, Space.Self);
            float t = time / life;
            if (t >= 1f) { Destroy(gameObject); return; }
            transform.localScale = size * (t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f);
        }
    }

    /// <summary>A spike rising out of the ground, standing, then sinking back or shattering into shards.</summary>
    internal sealed class SpikeMotion : MonoBehaviour
    {
        /// <summary>Scale of the model: its height (animated) and its width.</summary>
        public float Height = 1f, Width = 1f, Rise = 0.12f, Stand = 0.4f;
        public bool Shatter, Hold;
        private float time;

        private void Update()
        {
            time += Time.deltaTime;
            float y;
            if (time < Rise)
            {
                float t = time / Rise;
                y = Height * (1f + 0.25f * Mathf.Sin(t * Mathf.PI)) * t; // shoots up, a little past its height
            }
            else if (Hold || time < Rise + Stand) y = Height;
            else
            {
                if (Shatter)
                {
                    BloodFx.ShardBurst(transform.position + transform.up * Height * 0.5f, 6, 1.6f);
                    Destroy(gameObject);
                    return;
                }
                float t = (time - Rise - Stand) / 0.35f;
                if (t >= 1f) { Destroy(gameObject); return; }
                y = Height * (1f - t);
            }
            transform.localScale = new Vector3(Width, Mathf.Max(0.001f, y), Width);
        }
    }

    /// <summary>A blood wisp's flight: it lifts off the corpse, arcs over and dives into the ritual.</summary>
    internal sealed class WispFlight : MonoBehaviour
    {
        public Vector3 From, To;
        public float Duration = 1f;
        public Action OnArrive;
        private float time;
        private readonly float wobble = UnityEngine.Random.Range(0f, 6.28f);

        private void Update()
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / Duration);
            float e = t * t * (3f - 2f * t);
            Vector3 p = Vector3.Lerp(From, To, e);
            p.y += Mathf.Sin(t * Mathf.PI) * (0.8f + 0.1f * Vector3.Distance(From, To));
            p += new Vector3(Mathf.Sin(wobble + t * 9f), 0f, Mathf.Cos(wobble + t * 7f)) * 0.12f * Mathf.Sin(t * Mathf.PI);
            transform.position = p;
            if (t < 1f) return;
            try { OnArrive?.Invoke(); }
            catch (Exception ex) { Plugin.Log.LogError($"Blood wisp failed: {ex}"); }
            var trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.emitting = false;
            foreach (Transform child in transform) Destroy(child.gameObject);
            Destroy(this);
            Destroy(gameObject, 0.35f);
        }
    }

    /// <summary>
    /// A missile of the entombed tower: a voxel model flying from a point to a point (or a moving monster) in a straight
    /// line or an arc, nose first or tumbling, with a glowing trail; calls back where it lands.
    /// </summary>
    internal sealed class BloodMissile : MonoBehaviour
    {
        private Vector3 from, point, last;
        private Enemy target;
        private float duration, time, arc, spin;
        private Action<Vector3> onArrive;
        private Action<Vector3, Vector3> onStep;
        private Transform art;
        private bool done;

        /// <param name="spin">Tumble in degrees a second (0: nose first along the flight).</param>
        /// <param name="onStep">Called every frame with the last and new position (piercing missiles hit along the way).</param>
        /// <param name="glow">Size of the red glow round it (-1: four times the trail's width; 0: none).</param>
        public static BloodMissile Launch(string model, float scale, Vector3 from, Enemy target, Vector3 point, float duration, float arc, float spin,
                                          Action<Vector3> onArrive, Action<Vector3, Vector3> onStep = null, float trailWidth = 0.12f, float glow = -1f,
                                          float trailTime = 0.22f)
        {
            var go = new GameObject("TR_BloodMissile");
            go.transform.position = from;
            var m = go.AddComponent<BloodMissile>();
            m.from = m.last = from; m.target = target; m.point = point; m.duration = Mathf.Max(0.05f, duration); m.arc = arc; m.spin = spin;
            m.onArrive = onArrive; m.onStep = onStep;
            m.art = BloodFx.Model(model, scale, go.transform).transform;
            float glowSize = glow < 0f ? trailWidth * 4f : glow;
            if (glowSize > 0f) SoulFx.GlowBillboard("Glow", go.transform, new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, 0.45f), glowSize);
            if (trailWidth > 0f)
            {
                TrailRenderer trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = Fx.GlowMaterial;
                trail.time = trailTime;
                trail.minVertexDistance = 0.05f;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, trailWidth), new Keyframe(1f, 0f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(BloodFx.Ice, 0f), new GradientColorKey(BloodFx.Blood, 1f) },
                          new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = g;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return m;
        }

        private void Update()
        {
            if (done) return;
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            if (target != null && Combat.IsAlive(target)) point = target.transform.position + Vector3.up * 0.25f;
            Vector3 p = Vector3.Lerp(from, point, t) + Vector3.up * (arc * 4f * t * (1f - t));
            Vector3 v = p - last;
            transform.position = p;
            if (art != null)
            {
                if (spin != 0f) art.Rotate(new Vector3(0.7f, 1f, 0.3f), spin * Time.deltaTime, Space.Self);
                else if (v.sqrMagnitude > 1e-8f) art.rotation = Quaternion.LookRotation(v.normalized, Vector3.up);
            }
            try { onStep?.Invoke(last, p); }
            catch (Exception ex) { Plugin.Log.LogError($"Blood missile failed: {ex}"); }
            last = p;
            if (t < 1f) return;
            done = true;
            if (art != null) Destroy(art.gameObject);
            foreach (Transform child in transform) Destroy(child.gameObject);
            var tr = GetComponent<TrailRenderer>();
            if (tr != null) tr.emitting = false;
            Destroy(gameObject, 0.3f);
            try { onArrive?.Invoke(p); }
            catch (Exception ex) { Plugin.Log.LogError($"Blood missile failed: {ex}"); }
        }
    }
}
