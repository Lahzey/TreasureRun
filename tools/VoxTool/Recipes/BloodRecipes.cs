using System;
using TreasureRun.Vox;
using static VoxTool.Recipes.VoxCanvas;

namespace VoxTool.Recipes
{
    /// <summary>
    /// The Blood Ritual (docs/poi-plan.md §10): the ritual circle on its 3x3 cells, the seal over its centre, the four
    /// pillars (one per rite, dark and lit), the spikes of frozen blood that entomb the tower, and the entombed tower's
    /// missiles. Axes: x across, y forward, z up; 0.1 per voxel for the circle, pillars and spikes (the 30 x 30 circle is
    /// the 3 x 3 cells). The camera looks from low x and high y. Missiles are built along +y (their nose at high y), the
    /// game turns them along their flight.
    /// </summary>
    public static class BloodRecipes
    {
        private static readonly uint Basalt = C(58, 50, 55), BasaltAlt = C(68, 59, 63), BasaltDark = C(40, 34, 38), Crack = C(30, 25, 28);
        private static readonly uint Rim = C(84, 75, 78), RimLight = C(102, 92, 94), Plate = C(90, 82, 84), PlateLine = C(72, 64, 67);
        private static readonly uint Blood = C(128, 12, 24), BloodDeep = C(88, 6, 16), BloodShine = C(176, 34, 46), Inlay = C(104, 14, 24);
        private static readonly uint Wax = C(176, 160, 132), WaxShade = C(146, 132, 108), Wick = C(40, 30, 26), Flame = C(255, 150, 70), FlameCore = C(255, 226, 150);
        private static readonly uint Bone = C(150, 140, 122), BoneShade = C(118, 108, 92), Socket = C(36, 28, 28);
        private static readonly uint Iron = C(62, 60, 66), IronLight = C(92, 90, 98), Ash = C(54, 46, 46), Ember = C(255, 96, 60), EmberCore = C(255, 196, 120);
        private static readonly uint RuneDark = C(70, 16, 22), RuneLit = C(255, 72, 72), RuneLitCore = C(255, 176, 168);

        // Frozen blood: dark inside, red faces, bright edges, pale tips.
        private static readonly uint IceCore = C(104, 8, 22), IceFace = C(170, 22, 42), IceFaceAlt = C(150, 16, 34), IceEdge = C(232, 88, 104), IceTip = C(255, 178, 186),
                                     IceStreak = C(214, 60, 78);

        private const float Cx = 14.5f, Cy = 14.5f;

        private static float Dist(float x, float y, float cx, float cy) => (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

        // ------------------------------------------------------------------ the circle

        /// <summary>
        /// The ritual circle: a dais of dark basalt slabs with cracks and old blood stains, a curb of rim stones, a channel
        /// of blood running round it between two rims, a pentagram inlaid in red inside a ring, the plate in the middle
        /// where the tower stands, candles on the four edge cells and a skull with bones on the right.
        /// </summary>
        public static VoxModel Circle()
        {
            var c = new VoxCanvas(30, 30, 7);
            for (int x = 0; x < 30; x++)
                for (int y = 0; y < 30; y++)
                {
                    float d = Dist(x, y, Cx, Cy);
                    if (d > 14.6f) continue;
                    // Slabs: rings of stones split along spokes, with joints and the odd crack.
                    double a = Math.Atan2(y - Cy, x - Cx);
                    int ring = (int)(d / 3.2f), spoke = (int)Math.Floor((a + Math.PI) / (2 * Math.PI) * (8 + ring * 4));
                    bool joint = Math.Abs(d - Math.Round(d / 3.2f) * 3.2f) < 0.35f && d > 5.5f;
                    uint stone = (ring + spoke) % 2 == 0 ? Basalt : BasaltAlt;
                    if (joint) stone = BasaltDark;
                    if (Hash(x, y, 0, 5) < 0.05f) stone = Crack;
                    if (Hash(x / 2, y / 2, 0, 9) < 0.07f && d > 5.5f) stone = BloodDeep; // old stains
                    c.Set(x, y, 0, stone);
                    if (d < 5.1f) c.Set(x, y, 1, (x + y) % 5 == 0 ? PlateLine : Plate);              // the plate
                    else if (d > 9.6f && d < 10.4f) c.Set(x, y, 1, Rim);                               // inner rim
                    else if (d >= 10.4f && d <= 11.8f) c.Set(x, y, 0, Hash(x, y, 1, 3) < 0.25f ? BloodShine : Blood); // the channel
                    else if (d > 11.8f && d < 12.6f) c.Set(x, y, 1, Rim);                              // outer rim
                    else if (d > 13.6f && (int)((a + Math.PI) / (2 * Math.PI) * 28) % 2 == 0) c.Set(x, y, 1, Hash(x, y, 1, 7) < 0.3f ? RimLight : Rim); // curb
                }
            // The pentagram in its ring (inlaid, flush with the slabs).
            for (int x = 0; x < 30; x++)
                for (int y = 0; y < 30; y++)
                {
                    float d = Dist(x, y, Cx, Cy);
                    if (d > 7.9f && d < 8.7f) c.Set(x, y, 0, Inlay);
                }
            var pts = new (float x, float y)[5];
            for (int k = 0; k < 5; k++)
            {
                double a = -Math.PI / 2 + k * 2 * Math.PI / 5 + Math.PI / 4;
                pts[k] = (Cx + 8.2f * (float)Math.Cos(a), Cy + 8.2f * (float)Math.Sin(a));
            }
            for (int k = 0; k < 5; k++)
            {
                var (ax, ay) = pts[k];
                var (bx, by) = pts[(k + 2) % 5];
                for (float t = 0f; t <= 1f; t += 0.02f)
                {
                    int x = (int)Math.Round(ax + (bx - ax) * t), y = (int)Math.Round(ay + (by - ay) * t);
                    if (Dist(x, y, Cx, Cy) >= 5.1f) c.Set(x, y, 0, Inlay);
                }
            }
            // Candles on the four edge cells (outside the channel), each a little cluster.
            foreach (var (ex, ey) in new[] { (14.5f, 1.8f), (14.5f, 27.2f), (1.8f, 14.5f), (27.2f, 14.5f) })
            {
                Candle(c, (int)Math.Round(ex - 1), (int)Math.Round(ey), 4);
                Candle(c, (int)Math.Round(ex + 1), (int)Math.Round(ey + (ey < 15 ? 1 : -1)), 3);
                Candle(c, (int)Math.Round(ex + (ex < 15 ? 1 : -1)), (int)Math.Round(ey - 1), 5);
            }
            // A skull with bones by the right edge cell (towards the camera's right: low x, low y).
            Skull(c, 6, 9);
            c.Line(4, 12, 1, 8, 13, 1, Bone);
            c.Line(9, 5, 1, 11, 8, 1, BoneShade);
            return c.ToModel("blood_circle");
        }

        private static void Candle(VoxCanvas c, int x, int y, int h)
        {
            for (int z = 1; z <= h; z++) c.Set(x, y, z, z == h ? WaxShade : Wax);
            c.Set(x, y, h + 1, Wick);
            if (h + 2 < c.SizeZ) c.Set(x, y, h + 2, Flame);
            c.Set(x + 1, y, 1, WaxShade); // a drip of wax
        }

        private static void Skull(VoxCanvas c, int x, int y)
        {
            c.Box(x, y, 1, x + 2, y + 2, 3, Bone);
            c.Box(x, y + 2, 1, x + 2, y + 2, 1, BoneShade);
            c.Set(x, y + 2, 2, Socket); c.Set(x + 2, y + 2, 2, Socket); // eye sockets facing the camera
            c.Set(x + 1, y + 2, 1, Socket);
        }

        /// <summary>The seal over the centre: a stone disc with a red sigil and a blood gem, sitting on the plate (z 2-3).</summary>
        public static VoxModel Seal()
        {
            var c = new VoxCanvas(11, 11, 4);
            const float m = 5f;
            for (int x = 0; x < 11; x++)
                for (int y = 0; y < 11; y++)
                {
                    float d = Dist(x, y, m, m);
                    if (d > 5.3f) continue;
                    c.Set(x, y, 2, d > 4.6f ? RimLight : Rim);
                    uint top = d > 4.6f ? RimLight : d > 3.6f && d < 4.3f ? Inlay : Plate;
                    double a = Math.Atan2(y - m, x - m);
                    int spoke = (int)Math.Round((a + Math.PI) / (2 * Math.PI) * 5) % 5;
                    double sa = spoke * 2 * Math.PI / 5 - Math.PI;
                    if (d < 3.6f && Math.Abs(Math.Sin(a - sa)) * d < 0.6f) top = Inlay;
                    c.Set(x, y, 3, top);
                }
            c.Set(5, 5, 3, BloodShine);
            return c.ToModel("blood_seal");
        }

        // ------------------------------------------------------------------ pillars

        public static VoxModel Pillar7() => Pillar(7, false);
        public static VoxModel Pillar7Lit() => Pillar(7, true);
        public static VoxModel Pillar11() => Pillar(11, false);
        public static VoxModel Pillar11Lit() => Pillar(11, true);
        public static VoxModel Pillar14() => Pillar(14, false);
        public static VoxModel Pillar14Lit() => Pillar(14, true);

        /// <summary>
        /// A slim ritual obelisk <paramref name="h"/> voxels tall: a stepped base and a 3x3 shaft of basalt carved with
        /// runes (dark, or glowing red once its rite is done) up to its flat top, girt by a band of darker stone. All
        /// stone: no metal, no cap (the game puts a red glow over the top when it is lit).
        /// </summary>
        private static VoxModel Pillar(int h, bool lit)
        {
            var c = new VoxCanvas(5, 5, h);
            c.Box(0, 0, 0, 4, 4, 0, BasaltDark);
            c.Box(1, 1, 1, 3, 3, 1, Rim);
            for (int z = 2; z < h; z++)
                for (int x = 1; x <= 3; x++)
                    for (int y = 1; y <= 3; y++)
                    {
                        bool face = x != 2 || y != 2;
                        uint col = Hash(x, y, z, 13) < 0.5f ? Basalt : BasaltAlt;
                        if (face && z % 3 != 1 && Hash(x * 3 + y, z, 0, 17) < 0.45f) col = lit ? (Hash(x, y, z, 2) < 0.3f ? RuneLitCore : RuneLit) : RuneDark;
                        c.Set(x, y, z, col);
                    }
            c.Box(1, 1, 3, 3, 3, 3, BasaltDark);
            return c.ToModel(lit ? $"blood_pillar_{h}_lit" : $"blood_pillar_{h}");
        }

        // ------------------------------------------------------------------ spikes of frozen blood

        public static VoxModel SpikeSmall() => Spike(5, 9, 3);
        public static VoxModel SpikeMedium() => Spike(7, 15, 5);
        public static VoxModel SpikeLarge() => Spike(9, 23, 7);

        /// <summary>
        /// A crystal of frozen blood standing on its base: a diamond cross-section (a square turned 45°) tapering to a
        /// point, faceted: dark inside, red faces, bright edges along the four ridges, pale at the tip, a few light streaks.
        /// </summary>
        private static VoxModel Spike(int w, int h, int seed)
        {
            var c = new VoxCanvas(w, w, h);
            float m = (w - 1) / 2f, r0 = m + 0.5f;
            for (int z = 0; z < h; z++)
            {
                float t = z / (float)(h - 1);
                float r = r0 * (1f - t) + 0.35f;
                // A slight twist up the spike.
                double tw = t * 0.5;
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < w; y++)
                    {
                        float dx = x - m, dy = y - m;
                        float ux = (float)(dx * Math.Cos(tw) - dy * Math.Sin(tw)), uy = (float)(dx * Math.Sin(tw) + dy * Math.Cos(tw));
                        float l1 = Math.Abs(ux) + Math.Abs(uy);
                        if (l1 > r) continue;
                        uint col = l1 < r - 1.2f ? IceCore : (ux + uy > 0 ? IceFace : IceFaceAlt);
                        bool ridge = Math.Min(Math.Abs(ux), Math.Abs(uy)) < 0.55f && l1 > r - 1.2f;
                        if (ridge) col = IceEdge;
                        if (Hash(x, y, z, seed) < 0.07f && l1 > r - 1.2f) col = IceStreak;
                        if (t > 0.8f) col = ridge || Hash(x, y, z, seed + 1) < 0.5f ? IceTip : IceEdge;
                        c.Set(x, y, z, col);
                    }
            }
            return c.ToModel($"blood_spike_{h}");
        }

        // ------------------------------------------------------------------ missiles

        /// <summary>
        /// A ballista bolt of frozen blood (the Blood Volley), its point at high y: a thick shaft banded with dark blood, a
        /// broad flat head with bright edges and a pale point, and four vanes of ice at the back, like the Ballista's own.
        /// </summary>
        public static VoxModel Lance()
        {
            var c = new VoxCanvas(9, 26, 9);
            const int m = 4;
            // The shaft: a cross of five voxels, banded.
            for (int y = 3; y < 18; y++)
            {
                uint face = y % 5 == 0 ? BloodDeep : y % 5 == 1 ? IceStreak : IceFace;
                c.Set(m, y, m, IceCore);
                c.Set(m - 1, y, m, face); c.Set(m + 1, y, m, y % 5 == 0 ? BloodDeep : IceFaceAlt);
                c.Set(m, y, m + 1, y % 5 == 0 ? BloodDeep : IceEdge); c.Set(m, y, m - 1, face);
            }
            // The head: a flat blade, widest just past the socket, with a raised spine and a pale point.
            for (int y = 17; y < 26; y++)
            {
                int half = y < 19 ? 2 + (y - 17) : Math.Max(0, (25 - y) * 4 / 6);
                for (int x = m - half; x <= m + half; x++)
                {
                    bool edge = Math.Abs(x - m) == half;
                    c.Set(x, y, m, y > 22 ? IceTip : edge ? IceEdge : IceFace);
                }
                if (y < 24) { c.Set(m, y, m + 1, IceEdge); c.Set(m, y, m - 1, IceFaceAlt); }
            }
            c.Box(m - 1, 16, m - 1, m + 1, 16, m + 1, BloodDeep); // the socket's binding
            // Fletching: four vanes, longest at the back.
            for (int y = 0; y < 7; y++)
            {
                int span = y < 3 ? 3 : y < 5 ? 2 : 1;
                for (int k = 1; k <= span; k++)
                {
                    uint vane = k == span ? IceTip : IceEdge;
                    c.Set(m - k, y, m, vane); c.Set(m + k, y, m, vane);
                    c.Set(m, y, m + k, vane); c.Set(m, y, m - k, vane);
                }
                c.Set(m, y, m, IceCore);
            }
            return c.ToModel("blood_lance");
        }

        /// <summary>The Blood Comet: a rough ball of frozen blood bristling with short spikes.</summary>
        public static VoxModel Comet()
        {
            var c = new VoxCanvas(11, 11, 11);
            const float m = 5f;
            c.Ellipsoid(m, m, m, 3.6f, 3.6f, 3.6f, IceCore);
            c.Recolor((x, y, z, col) => c.IsSideSurface(x, y, z) || z == 0 || c.Get(x, y, z + 1) == 0, IceFace);
            c.Recolor((x, y, z, col) => Hash(x, y, z, 21) < 0.25f && col == IceFace, IceEdge);
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1), (1, 1, 1), (-1, -1, 1), (1, -1, -1), (-1, 1, -1) })
            {
                float l = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                c.Line(m + dx * 3f / l, m + dy * 3f / l, m + dz * 3f / l, m + dx * 5.2f / l, m + dy * 5.2f / l, m + dz * 5.2f / l, IceTip);
            }
            return c.ToModel("blood_comet");
        }

        /// <summary>An icicle of frozen blood (Blood Hail): its point at high y.</summary>
        public static VoxModel Icicle()
        {
            var c = new VoxCanvas(3, 12, 3);
            for (int y = 0; y < 12; y++)
            {
                bool thick = y < 7;
                c.Set(1, y, 1, y > 8 ? IceTip : IceFace);
                if (thick) { c.Set(0, y, 1, IceEdge); c.Set(2, y, 1, IceFaceAlt); c.Set(1, y, 0, IceCore); c.Set(1, y, 2, IceEdge); }
            }
            return c.ToModel("blood_icicle");
        }

        /// <summary>
        /// A blade of red ice (Blood Maelstrom): a flat crescent (x-y), thick along its spine, sharp and bright along the
        /// outer edge, pale at both tips; spun about its axis as it flies.
        /// </summary>
        public static VoxModel Whirl()
        {
            var c = new VoxCanvas(13, 13, 2);
            const float m = 6f;
            for (int x = 0; x < 13; x++)
                for (int y = 0; y < 13; y++)
                {
                    float d = Dist(x, y, m, m), cut = Dist(x, y, m + 2.6f, m + 1.2f);
                    if (d > 6.2f || cut < 4.6f) continue;
                    bool edge = d > 5.2f, tip = cut < 5.4f;
                    c.Set(x, y, 0, tip ? IceTip : edge ? IceEdge : d < 3.2f ? IceCore : IceFace);
                    if (!edge && !tip) c.Set(x, y, 1, d < 3.2f ? IceFaceAlt : IceStreak);
                }
            return c.ToModel("blood_whirl");
        }

        private static readonly uint Glass = C(196, 220, 228), GlassShade = C(158, 186, 198), GlassShine = C(240, 250, 252), BloodGlint = C(214, 96, 104),
                                     Brass = C(150, 112, 52), BrassDark = C(104, 74, 34);

        /// <summary>
        /// A vial of rotten blood (Blood Rot), upright along z: a glass cylinder full of dark blood to two thirds, bubbles in
        /// it, glints down the glass; capped at both ends in blackened iron with a brass rim, bone rivets and glowing red
        /// runes; four iron straps joining the caps; a horned finial on top (a cultist's reliquary, not a lab's).
        /// </summary>
        public static VoxModel Flask()
        {
            var c = new VoxCanvas(11, 11, 19);
            const float m = 5f;
            // The glass and the blood in it (z 3-14).
            for (int z = 3; z <= 14; z++)
                for (int x = 0; x < 11; x++)
                    for (int y = 0; y < 11; y++)
                    {
                        float d = Dist(x, y, m, m);
                        if (d > 3.6f) continue;
                        bool surface = d > 2.6f;
                        bool blood = z <= 10;
                        uint col = blood ? (surface ? (Hash(x, y, z, 41) < 0.3f ? Blood : BloodDeep) : BloodDeep) : (surface ? ((x + z) % 4 == 0 ? GlassShade : Glass) : Glass);
                        if (blood && surface && z == 10) col = BloodShine;                        // the blood's surface against the glass
                        if (blood && surface && Hash(x, y, z, 43) < 0.06f) col = BloodShine;      // bubbles
                        // Glints down the glass on the side towards the light (low x, high y).
                        if (surface && x - y <= -4 && x - y >= -5) col = blood ? BloodGlint : GlassShine;
                        c.Set(x, y, z, col);
                    }
            // The caps: blackened iron discs, a brass rim, bone rivets, red runes (bottom z 0-2, top z 15-17).
            void Cap(int z0, int z1, int rimZ, int runeZ)
            {
                for (int z = z0; z <= z1; z++)
                    for (int x = 0; x < 11; x++)
                        for (int y = 0; y < 11; y++)
                        {
                            float d = Dist(x, y, m, m);
                            float r = z == rimZ ? 5.2f : 4.4f;
                            if (d > r) continue;
                            uint col = Hash(x, y, z, 47) < 0.4f ? IronLight : Iron;
                            if (z == rimZ) col = d > 4.3f ? (Hash(x, y, z, 49) < 0.3f ? BrassDark : Brass) : Iron;
                            if (z == rimZ && d > 4.4f && (int)((Math.Atan2(y - m, x - m) + Math.PI) / (2 * Math.PI) * 8 + 0.5) % 2 == 0 && d < 5.0f) col = Bone; // rivets
                            if (z == runeZ && d > 3.4f && Hash(x, y, z, 51) < 0.45f) col = RuneLit;
                            c.Set(x, y, z, col);
                        }
            }
            Cap(0, 2, 1, 2);
            Cap(15, 17, 16, 15);
            // Four iron straps joining the caps, on the diagonals.
            foreach (var (sx, sy) in new[] { (2, 2), (8, 2), (2, 8), (8, 8) })
                for (int z = 3; z <= 14; z++) c.Set(sx, sy, z, z % 4 == 1 ? Bone : Iron);
            // A horned finial: a small iron knob with two curling horns.
            c.Box(4, 4, 18, 6, 6, 18, Iron);
            c.Set(5, 5, 18, RuneLit);
            c.Set(3, 5, 18, Bone); c.Set(7, 5, 18, Bone);
            return c.ToModel("blood_flask");
        }

        /// <summary>A thorn of frozen blood planted in the path (Blood Thorns): a cluster of three spikes on a frozen pool.</summary>
        public static VoxModel Thorn()
        {
            var c = new VoxCanvas(7, 7, 7);
            for (int x = 0; x < 7; x++)
                for (int y = 0; y < 7; y++)
                    if (Dist(x, y, 3, 3) < 3.3f) c.Set(x, y, 0, Hash(x, y, 0, 4) < 0.3f ? BloodShine : Blood);
            c.Line(3, 3, 1, 3, 3, 6, IceTip);
            c.Line(3, 3, 1, 3, 3, 4, IceFace, 0.6f);
            c.Line(2, 2, 1, 0.5f, 1.5f, 4, IceEdge);
            c.Line(4, 3, 1, 6, 4, 3.5f, IceEdge);
            c.Line(3, 4, 1, 2.5f, 6, 3, IceFace);
            return c.ToModel("blood_thorn");
        }

        /// <summary>A boulder of frozen blood (Blood Boulder): a lumpy ball with crystal knobs.</summary>
        public static VoxModel Boulder()
        {
            var c = new VoxCanvas(13, 13, 13);
            const float m = 6f;
            c.Ellipsoid(m, m, m, 5.6f, 5.4f, 5.5f, IceCore);
            for (int k = 0; k < 9; k++)
            {
                float px = m + 4.4f * (float)Math.Cos(k * 2.4), py = m + 4.4f * (float)Math.Sin(k * 2.4), pz = m + 4.4f * (float)Math.Cos(k * 1.3);
                c.Ellipsoid(px, py, pz, 1.7f, 1.7f, 1.7f, IceCore);
            }
            c.Recolor((x, y, z, col) => c.IsSideSurface(x, y, z) || c.Get(x, y, z + 1) == 0 || c.Get(x, y, z - 1) == 0, IceFace);
            c.Recolor((x, y, z, col) => col == IceFace && Hash(x, y, z, 8) < 0.22f, IceEdge);
            c.Recolor((x, y, z, col) => col == IceFace && Hash(x, y, z, 9) < 0.1f, IceStreak);
            return c.ToModel("blood_boulder");
        }

        /// <summary>
        /// The Blood Blade: a giant sword of frozen blood, its point at high y (it falls point first): a blade with a
        /// bright edge and a dark fuller, a crossguard with hooked ends, a wrapped grip and a pommel.
        /// </summary>
        public static VoxModel Blade()
        {
            var c = new VoxCanvas(13, 36, 3);
            const int m = 6;
            for (int y = 9; y < 36; y++)
            {
                int half = y < 31 ? 2 : Math.Max(0, (35 - y) / 2);
                for (int x = m - half; x <= m + half; x++)
                {
                    bool edge = Math.Abs(x - m) == half;
                    c.Set(x, y, 1, y > 32 ? IceTip : edge ? IceEdge : x == m ? IceCore : IceFace);
                    if (!edge && half > 0) { c.Set(x, y, 0, IceFaceAlt); c.Set(x, y, 2, IceFaceAlt); }
                }
            }
            // Crossguard, hooked at the ends.
            c.Box(0, 7, 0, 12, 8, 2, IceFace);
            c.Box(0, 7, 1, 12, 8, 1, IceEdge);
            c.Set(0, 9, 1, IceTip); c.Set(12, 9, 1, IceTip); c.Set(0, 6, 1, IceEdge); c.Set(12, 6, 1, IceEdge);
            // Grip and pommel.
            for (int y = 2; y < 7; y++) c.Box(m - 1, y, 0, m + 1, y, 2, y % 2 == 0 ? BloodDeep : Blood);
            c.Box(m - 1, 0, 0, m + 1, 1, 2, IceEdge);
            c.Set(m, 0, 1, IceTip);
            return c.ToModel("blood_blade");
        }

        /// <summary>A raven of red ice (Blood Ravens), without its wings: a body, a head with glowing eyes and a beak (at high y), a tail fan.</summary>
        public static VoxModel Raven()
        {
            var c = new VoxCanvas(7, 15, 6);
            c.Ellipsoid(3f, 6.5f, 2.6f, 2.2f, 4.6f, 2.1f, IceCore);
            c.Ellipsoid(3f, 11.2f, 3.4f, 1.8f, 1.9f, 1.7f, IceCore);
            c.Recolor((x, y, z, col) => c.Get(x, y, z + 1) == 0 || c.IsSideSurface(x, y, z), IceFaceAlt);
            c.Recolor((x, y, z, col) => z >= 3 && col == IceFaceAlt && Hash(x, y, z, 6) < 0.35f, IceEdge);
            c.Set(3, 13, 3, IceTip); c.Set(3, 14, 3, IceTip); c.Set(3, 13, 2, IceEdge); // beak
            c.Set(2, 12, 4, RuneLit); c.Set(4, 12, 4, RuneLit);                     // eyes
            for (int y = 0; y < 3; y++) for (int x = 3 - (2 - y / 2); x <= 3 + (2 - y / 2); x++) c.Set(x, y, 2, y == 0 && (x + y) % 2 == 0 ? IceEdge : IceFaceAlt); // tail fan
            return c.ToModel("blood_raven");
        }

        /// <summary>A raven's left wing: rooted at high x, the long feathers fanning out to the tip at low x.</summary>
        public static VoxModel RavenWing()
        {
            var c = new VoxCanvas(12, 8, 1);
            for (int x = 0; x < 12; x++)
            {
                int depth = x > 8 ? 5 : x > 4 ? 6 : 7 - (4 - x) / 2;
                for (int y = 0; y < depth; y++)
                {
                    bool feather = y < depth - 2 && (x + y) % 3 == 0;
                    c.Set(x, y + (8 - depth) / 2, 0, x < 3 ? (feather ? IceTip : IceEdge) : feather ? IceEdge : x > 9 ? IceCore : IceFace);
                }
            }
            return c.ToModel("blood_raven_wing");
        }
    }
}
