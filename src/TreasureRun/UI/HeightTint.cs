using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.UI
{
    /// <summary>
    /// Height made visible (every mode): grass higher than plain ground is a little paler, a whiter grey the higher it
    /// lies, so two neighbouring cells (or a cell and the house next to it) show whether they are at the same height.
    /// Subtle on purpose: one level of difference can just be told apart.
    /// <para>
    /// The vanilla terrain meshes are not readable (and Unity 2021.1 can't read their GPU buffers), so their colours
    /// can't be changed per height. Each tile gets an overlay instead: one unlit, see-through mesh of quads just above
    /// the top of every raised grass cell (heights in thirds; plain grass is level 1, hills 2-4):
    /// </para>
    /// <list type="bullet">
    /// <item>heights from raycasts that only count the tile's own terrain colliders (Grass layer)</item>
    /// <item>grass only: the tile is rendered once from straight above by a hidden camera that sees only the Grass layer,
    /// and only cells whose colour is green count (the stone castles in some tiles, sand, crystals don't)</item>
    /// <item>a tile is tinted once it has stood still for a second, and again whenever its terrain colliders or its place
    /// change (Points of Interest rebuild a section's terrain), so an overlay never belongs to terrain that is gone</item>
    /// </list>
    /// </summary>
    [HarmonyPatch]
    internal sealed class HeightTint : MonoBehaviour
    {
        public const string OverlayName = "TR_HeightTint";
        /// <summary>The colour cells blend towards, and how much more of it each level above plain grass adds.</summary>
        public static readonly Color Pale = new Color(0.86f, 0.88f, 0.9f);
        public const float AlphaPerLevel = 0.06f;
        /// <summary>Height of the overlay above the grass (enough to stay clear of z-fighting at the game's camera distance).</summary>
        private const float Lift = 0.015f;
        private const int PlainLevel = 1;
        /// <summary>A tile is tinted after it has kept its terrain and place this long (seconds, unscaled).</summary>
        private const float SettleTime = 1f;
        /// <summary>Pixels per cell of the colour render.</summary>
        private const int PixelsPerCell = 8;

        private sealed class State
        {
            public int Signature;
            public float Since;
            public GameObject Overlay;
            public int BuiltFor;
        }

        private readonly Dictionary<TerrainTile, State> states = new Dictionary<TerrainTile, State>();
        private float nextScan;
        private Camera probe;
        private RenderTexture probeTarget;
        private Texture2D probePixels;

        /// <summary>Alpha of the overlay on a cell of this height level (0 on plain grass and below).</summary>
        public static float AlphaFor(int level) => AlphaPerLevel * Mathf.Max(0, level - PlainLevel);

        /// <summary>A colour that reads as grass: green clearly ahead of red and blue (lit or in shadow).</summary>
        public static bool IsGrassColour(Color c) => c.g > 0.12f && c.g > c.r * 1.12f && c.g > c.b * 1.12f;

        [HarmonyPostfix, HarmonyPatch(typeof(TileManager), "Start")]
        private static void TileManagerStart(TileManager __instance)
        {
            if (__instance.GetComponent<HeightTint>() == null) __instance.gameObject.AddComponent<HeightTint>();
        }

        private void OnDestroy()
        {
            if (probeTarget != null) { probeTarget.Release(); Destroy(probeTarget); }
            if (probePixels != null) Destroy(probePixels);
            if (probe != null) Destroy(probe.gameObject);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.25f;
            int grass = LayerMask.NameToLayer("Grass");
            foreach (TerrainTile tile in FindObjectsOfType<TerrainTile>())
            {
                if (tile == null) continue;
                int sig = Signature(tile, grass);
                if (!states.TryGetValue(tile, out State s)) states[tile] = s = new State { Signature = sig, Since = Time.unscaledTime, BuiltFor = int.MinValue };
                if (s.Signature != sig) { s.Signature = sig; s.Since = Time.unscaledTime; }
                if (s.BuiltFor == sig || Time.unscaledTime - s.Since < SettleTime) continue;
                if (s.Overlay != null) Destroy(s.Overlay);
                s.Overlay = Build(tile, grass);
                s.BuiltFor = sig;
            }
            foreach (TerrainTile gone in states.Keys.Where(t => t == null).ToList()) states.Remove(gone);
        }

        /// <summary>The tile's terrain colliders and place: when they change, the overlay is rebuilt.</summary>
        private static int Signature(TerrainTile tile, int grass)
        {
            unchecked
            {
                Vector3 p = tile.transform.position;
                int h = Mathf.RoundToInt(p.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.y * 10f) * 19349663 ^ Mathf.RoundToInt(p.z * 10f) * 83492791
                        ^ Mathf.RoundToInt(tile.transform.eulerAngles.y);
                foreach (Collider c in tile.GetComponentsInChildren<Collider>())
                    if (c != null && c.gameObject.layer == grass && c.enabled) h = h * 31 + c.GetInstanceID();
                return h;
            }
        }

        /// <summary>The overlay of one tile (7 x 7 cells round its centre); null when nothing is raised.</summary>
        private GameObject Build(TerrainTile tile, int grassLayer)
        {
            Vector3 centre = tile.transform.position;
            int cx = Mathf.RoundToInt(centre.x), cz = Mathf.RoundToInt(centre.z);
            Color[] colours = RenderColours(cx, cz, grassLayer);

            var cells = new List<(int x, int z, int level)>();
            for (int x = cx - 3; x <= cx + 3; x++)
                for (int z = cz - 3; z <= cz + 3; z++)
                {
                    int? level = GrassLevel(tile, x, z, grassLayer);
                    if (level == null || AlphaFor(level.Value) <= 0f) continue;
                    if (colours != null && !IsGrassColour(colours[(x - cx + 3) * 7 + (z - cz + 3)])) continue;
                    cells.Add((x, z, level.Value));
                }
            if (cells.Count == 0) return null;

            var go = new GameObject(OverlayName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(tile.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var vertices = new List<Vector3>();
            var vertexColours = new List<Color>();
            var triangles = new List<int>();
            foreach (var (x, z, level) in cells)
            {
                var colour = new Color(Pale.r, Pale.g, Pale.b, AlphaFor(level));
                float y = level / 3f + Lift;
                int v = vertices.Count;
                foreach (Vector2 c in Corners)
                {
                    vertices.Add(go.transform.InverseTransformPoint(new Vector3(x + c.x, y, z + c.y)));
                    vertexColours.Add(colour);
                }
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }
            var mesh = new Mesh { name = OverlayName };
            mesh.SetVertices(vertices);
            mesh.SetColors(vertexColours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Fx.GlowMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>A cell's grass height level: the flat top of this tile's own terrain at the cell's centre.</summary>
        private static int? GrassLevel(TerrainTile tile, int x, int z, int grassLayer)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 80f, 1 << grassLayer, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit? top = null;
            foreach (RaycastHit h in hits)
                if (h.collider != null && h.collider.transform.IsChildOf(tile.transform) && h.distance < best) { best = h.distance; top = h; }
            if (top == null) return null;
            float y = top.Value.point.y;
            int level = Mathf.RoundToInt(y * 3f);
            if (Mathf.Abs(y - level / 3f) > 0.02f) return null; // not a flat cell top
            return level;
        }

        /// <summary>
        /// The colour of each of the tile's 7 x 7 cells seen from straight above (only the Grass layer, so towers, trees
        /// and houses don't hide it): a small render, averaged over the middle of each cell. Index (x + 3) * 7 + (z + 3)
        /// from the tile's centre. Null if it can't render (then every flat cell counts as grass).
        /// </summary>
        private Color[] RenderColours(int cx, int cz, int grassLayer)
        {
            try
            {
                int size = 7 * PixelsPerCell;
                if (probe == null)
                {
                    probe = new GameObject("TR_HeightTintProbe").AddComponent<Camera>();
                    probe.enabled = false;
                    probe.orthographic = true;
                    probe.orthographicSize = 3.5f;
                    probe.aspect = 1f;
                    probe.nearClipPlane = 0.1f;
                    probe.farClipPlane = 100f;
                    probe.clearFlags = CameraClearFlags.SolidColor;
                    probe.backgroundColor = Color.black;
                    probe.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // looking down, world +z up in the image
                    probeTarget = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32);
                    probePixels = new Texture2D(size, size, TextureFormat.RGBA32, false);
                }
                probe.cullingMask = 1 << grassLayer;
                probe.targetTexture = probeTarget;
                probe.transform.position = new Vector3(cx, 30f, cz);
                probe.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = probeTarget;
                probePixels.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                probePixels.Apply(false);
                RenderTexture.active = previous;
                probe.targetTexture = null;

                var result = new Color[49];
                for (int i = 0; i < 7; i++)
                    for (int j = 0; j < 7; j++)
                    {
                        // Cell (i, j) covers pixels [i * PPC, (i + 1) * PPC): average its middle half.
                        Color sum = Color.clear;
                        int n = 0;
                        for (int px = i * PixelsPerCell + PixelsPerCell / 4; px < (i + 1) * PixelsPerCell - PixelsPerCell / 4; px++)
                            for (int py = j * PixelsPerCell + PixelsPerCell / 4; py < (j + 1) * PixelsPerCell - PixelsPerCell / 4; py++)
                            {
                                sum += probePixels.GetPixel(px, py);
                                n++;
                            }
                        result[i * 7 + j] = n > 0 ? sum / n : Color.clear;
                    }
                return result;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Height tint: no colour render ({e.Message}); every flat cell counts as grass.");
                return null;
            }
        }

        // Counter-clockwise seen from above (the material draws both sides anyway).
        private static readonly Vector2[] Corners =
            { new Vector2(-0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, -0.5f) };
    }
}
