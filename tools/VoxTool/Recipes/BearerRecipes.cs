using System;
using System.Collections.Generic;
using System.IO;
using TreasureRun.Vox;
using static VoxTool.Recipes.VoxCanvas;

namespace VoxTool.Recipes
{
    /// <summary>
    /// The bearer waves' monsters (docs/custom-waves-plan.md §20), as separate parts the game animates
    /// (<c>Waves/BearerCreature.cs</c>). Axes: x across (+x is the creature's right), y forward (the way it walks), z up.
    ///
    /// Every part of a creature is drawn in the creature's whole grid (same size for all its parts), so at rest they line
    /// up without offsets: the game puts each part's pivot (a joint) at that joint's place. The troll, the turtle and the
    /// thief use the vanilla treasure chest's voxel size (0.1 × 0.625 × 0.75 = 0.046875 world units, part scale 0.46875),
    /// so the chest they carry (the real chest mesh in game) has their voxels' size. The architect is finer (0.3).
    ///
    /// <see cref="Composites"/> assembles each creature with the chest (from the vanilla extract) for checking the look.
    /// </summary>
    public static class BearerRecipes
    {
        // ------------------------------------------------------------------ the treasure troll (30 x 34 x 26, centre 15,17)

        private static readonly uint TSkin = C(52, 140, 52), TSkinDark = C(34, 100, 38), TSkinLight = C(84, 170, 70);
        private static readonly uint THair = C(96, 44, 12), TTusk = C(236, 222, 176), Black = C(16, 16, 16), TMouth = C(70, 24, 22);
        private static readonly uint TBelt = C(136, 98, 48), TFur = C(120, 84, 44), TFurDark = C(88, 60, 30), TStrap = C(104, 66, 32), Brass = C(206, 178, 84);
        private static readonly uint TClub = C(104, 70, 30), TClubDark = C(72, 46, 18), TClubLight = C(138, 98, 48), Iron = C(150, 150, 156), Nail = C(196, 190, 170);

        private static VoxCanvas Troll() => new VoxCanvas(30, 34, 28);

        public static VoxModel TrollBody()
        {
            var c = Troll();
            // A big round belly and broad, hunched shoulders.
            c.Ellipsoid(15f, 18f, 14f, 7.5f, 6f, 7f, TSkin);
            c.Ellipsoid(15f, 18f, 19f, 8.6f, 4.6f, 3f, TSkin);
            c.Recolor((x, y, z, col) => y >= 21 && z <= 15 && z >= 10, TSkinLight);
            c.Recolor((x, y, z, col) => y <= 14 || z >= 21, TSkinDark);
            // A fur skirt under a belt, ragged at the bottom.
            for (int x = 0; x < c.SizeX; x++)
                for (int y = 0; y < c.SizeY; y++)
                {
                    float d = (x + 0.5f - 15f) * (x + 0.5f - 15f) / (7.6f * 7.6f) + (y + 0.5f - 18f) * (y + 0.5f - 18f) / (6.4f * 6.4f);
                    if (d > 1f) continue;
                    int bottom = Hash(x, y, 0, 21) < 0.4f ? 5 : 6;
                    for (int z = bottom; z <= 8; z++) c.Set(x, y, z, Hash(x, y, z, 22) < 0.3f ? TFurDark : TFur);
                    if (d > 0.6f) { c.Set(x, y, 9, TBelt); c.Set(x, y, 10, TBelt); }
                }
            // Leather straps over the shoulders and down the front (the chest hangs on them behind), with buckles.
            foreach (float sx in new[] { 11.5f, 18.5f })
            {
                c.Recolor((x, y, z, col) => Math.Abs(x + 0.5f - sx) <= 1f && z >= 11 && (c.Get(x, y + 1, z) == 0 || c.Get(x, y, z + 1) == 0) && y >= 13, TStrap);
                int bx = (int)sx, by = FrontY(c, bx, 15);
                if (by >= 0) { c.Set(bx, by, 15, Brass); c.Set(bx, by, 14, Brass); }
            }
            return c.ToModel("troll_body");
        }

        /// <summary>Front-most filled y in a column (-1 if none).</summary>
        private static int FrontY(VoxCanvas c, int x, int z)
        {
            for (int y = c.SizeY - 1; y >= 0; y--) if (c.Get(x, y, z) != 0) return y;
            return -1;
        }

        /// <summary>A big head thrust forward: heavy jaw, brow, slit eyes, tusks, ears, the Troll's hair tuft.</summary>
        public static VoxModel TrollHead()
        {
            var c = Troll();
            c.Ellipsoid(15f, 25f, 22.5f, 4.8f, 4.3f, 4.3f, TSkin);
            c.Box(11, 24, 18, 19, 28, 20, TSkin);                 // the heavy jaw
            c.Box(11, 28, 23, 19, 29, 24, TSkinDark);             // brow ridge
            c.Box(12, 29, 22, 13, 29, 22, Black); c.Box(17, 29, 22, 18, 29, 22, Black); // slit eyes under it
            c.Box(14, 29, 20, 16, 30, 21, TSkinDark);             // a flat nose
            c.Box(12, 29, 19, 18, 29, 19, TMouth);                // the mouth line
            c.Box(12, 29, 19, 12, 29, 21, TTusk); c.Box(18, 29, 19, 18, 29, 21, TTusk); // tusks
            c.Box(8, 24, 22, 10, 25, 23, TSkin); c.Set(7, 24, 24, TSkinDark);   // ears
            c.Box(20, 24, 22, 22, 25, 23, TSkin); c.Set(23, 24, 24, TSkinDark);
            c.Box(13, 23, 26, 17, 26, 27, THair); c.Box(14, 24, 27, 16, 25, 27, THair); // hair tuft like the Troll's
            c.Recolor((x, y, z, col) => col == TSkin && y <= 22, TSkinDark);
            return c.ToModel("troll_head");
        }

        public static VoxModel TrollArmLeft() => TrollArm(left: true);
        public static VoxModel TrollArmRight() => TrollArm(left: false);

        /// <summary>Long, thick arms down to the knee, a wristband, a big fist (the right one grips the club).</summary>
        private static VoxModel TrollArm(bool left)
        {
            var c = Troll();
            int x0 = left ? 3 : 24, x1 = x0 + 3;
            float cx = (x0 + x1 + 1) / 2f;
            c.Ellipsoid(cx, 18f, 18.5f, 2.5f, 2.7f, 2.7f, TSkin); // the shoulder
            c.Box(x0, 16, 13, x1, 20, 19, TSkin);   // upper arm
            c.Box(x0, 17, 8, x1, 21, 13, TSkin);    // forearm, a little forward
            c.Box(x0, 17, 10, x1, 21, 10, TBelt);   // wristband
            c.Ellipsoid(cx, 19.5f, 7.5f, 2.4f, 2.4f, 2.2f, TSkinDark); // fist
            c.Recolor((x, y, z, col) => col == TSkin && (left ? x == x0 : x == x1), TSkinDark);
            return c.ToModel(left ? "troll_arm_left" : "troll_arm_right");
        }

        public static VoxModel TrollLegLeft() => TrollLeg(10);
        public static VoxModel TrollLegRight() => TrollLeg(17);

        private static VoxModel TrollLeg(int x0)
        {
            var c = Troll();
            c.Box(x0, 15, 1, x0 + 3, 19, 8, TSkin);
            c.Box(x0 - 1, 15, 0, x0 + 4, 21, 1, TSkinDark);  // a broad foot, toes forward
            foreach (int x in new[] { x0, x0 + 2, x0 + 4 }) c.Set(x, 21, 1, Nail);
            c.Recolor((x, y, z, col) => col == TSkin && z <= 3, TSkinDark);
            return c.ToModel("troll_leg");
        }

        /// <summary>A knotted club held forward and up, iron-studded.</summary>
        public static VoxModel TrollClub()
        {
            var c = Troll();
            c.Line(25.5f, 18f, 5f, 25.5f, 26f, 14f, TClubDark, 1f);
            c.Ellipsoid(25.5f, 27.5f, 16.5f, 2.8f, 2.8f, 3.6f, TClub);
            c.Recolor((x, y, z, col) => col == TClub && Hash(x, y, z, 31) < 0.25f, TClubLight);
            c.Recolor((x, y, z, col) => col == TClub && Hash(x, y, z, 32) < 0.15f, TClubDark);
            foreach (var (x, y, z) in new[] { (28, 28, 17), (23, 27, 16), (25, 30, 15), (26, 27, 20), (25, 25, 18) }) c.Set(x, y, z, Iron);
            return c.ToModel("troll_club");
        }

        // ------------------------------------------------------------------ the treasure turtle (26 x 40 x 24, centre 13,20)

        private static readonly uint USkin = C(118, 146, 68), USkinDark = C(84, 110, 48), USkinSpot = C(70, 92, 40);
        private static readonly uint UShell = C(86, 102, 48), UShellDark = C(54, 66, 30), UShellLight = C(128, 140, 64), URim = C(140, 112, 58), URimDark = C(104, 80, 40);
        private static readonly uint UBelly = C(214, 196, 120), UBellyDark = C(180, 160, 92), UBeak = C(196, 170, 96), White = C(244, 244, 236), Claw = C(226, 214, 180);
        private static readonly uint Rope = C(196, 166, 104), Board = C(132, 92, 52), BoardDark = C(92, 62, 34);

        private static VoxCanvas Turtle() => new VoxCanvas(26, 40, 24);

        /// <summary>Shell, belly plate and a wooden carrying frame on top (the chest stands on it, roped down).</summary>
        public static VoxModel TurtleBody()
        {
            var c = Turtle();
            c.Ellipsoid(13f, 19.5f, 3.5f, 10f, 13f, 1.8f, UBelly);
            c.Ellipsoid(13f, 19.5f, 3.8f, 12f, 15f, 9f, UShell, (x, y, z) => z >= 4);
            c.ClearBox(0, 0, 11, 25, 39, 23);
            // Scutes: a grid of dark seams with lighter middles, a brown rim of marginal plates.
            c.Recolor((x, y, z, col) => col == UShell && z >= 6 && ((x - 1) % 5 == 0 || (y - 2) % 5 == 0), UShellDark);
            c.Recolor((x, y, z, col) => col == UShell && Hash(x / 5, y / 5, 0, 41) < 0.5f, UShellLight);
            c.Recolor((x, y, z, col) => (col == UShell || col == UShellLight || col == UShellDark) && z <= 5, URim);
            c.Recolor((x, y, z, col) => col == URim && (x + y) % 4 == 0, URimDark);
            c.Recolor((x, y, z, col) => col == UBelly && (x + y) % 5 == 0, UBellyDark);
            // The carrying frame: planks across, posts down to the shell, two ropes over the shell's sides.
            c.Box(6, 11, 11, 19, 28, 11, Board);
            for (int y = 11; y <= 28; y += 3) c.Box(6, y, 11, 19, y, 11, BoardDark);
            foreach (var (x, y) in new[] { (6, 11), (19, 11), (6, 28), (19, 28), (6, 19), (19, 19) })
                for (int z = 10; z >= 4 && c.Get(x, y, z) == 0; z--) c.Set(x, y, z, BoardDark);
            foreach (int ry in new[] { 14, 25 })
                c.Recolor((x, y, z, col) => y == ry && z >= 5 && z <= 10 && (col == UShell || col == UShellLight || col == UShellDark || col == URim), Rope);
            return c.ToModel("turtle_body");
        }

        public static VoxModel TurtleHead()
        {
            var c = Turtle();
            c.Ellipsoid(13f, 33f, 6.2f, 2.6f, 3.2f, 2.4f, USkin);   // neck out of the shell
            c.Ellipsoid(13f, 36.5f, 7.5f, 3.1f, 3f, 2.8f, USkin);
            c.Recolor((x, y, z, col) => col == USkin && Hash(x, y, z, 42) < 0.18f, USkinSpot);
            c.Box(12, 39, 6, 14, 39, 7, UBeak); c.Set(13, 39, 5, UBeak);
            foreach (int x in new[] { 10, 16 }) { c.Set(x, 37, 8, Black); c.Set(x, 37, 9, USkinDark); c.Set(x, 38, 8, White); }
            c.Recolor((x, y, z, col) => col == USkin && z <= 5, USkinDark);
            return c.ToModel("turtle_head");
        }

        public static VoxModel TurtleLegFrontLeft() => TurtleLeg("turtle_leg_fl", 3f, 30f, 1);
        public static VoxModel TurtleLegFrontRight() => TurtleLeg("turtle_leg_fr", 23f, 30f, 1);
        public static VoxModel TurtleLegBackLeft() => TurtleLeg("turtle_leg_bl", 3f, 9f, -1);
        public static VoxModel TurtleLegBackRight() => TurtleLeg("turtle_leg_br", 23f, 9f, -1);

        private static VoxModel TurtleLeg(string name, float cx, float cy, int dir)
        {
            var c = Turtle();
            c.Ellipsoid(cx, cy, 2.6f, 2.6f, 3.2f, 2.6f, USkin);
            c.Recolor((x, y, z, col) => Hash(x, y, z, 43) < 0.2f, USkinSpot);
            c.Recolor((x, y, z, col) => z == 0, USkinDark);
            int fy = (int)(cy + 3.2f * dir);
            for (int x = (int)cx - 2; x <= (int)cx + 1; x += 2) c.Set(x, fy, 0, Claw);
            return c.ToModel(name);
        }

        public static VoxModel TurtleTail()
        {
            var c = Turtle();
            c.Line(13f, 6.5f, 4f, 13f, 2.5f, 2.5f, USkin, 1f);
            c.Set(13, 1, 2, USkinDark);
            return c.ToModel("turtle_tail");
        }

        // ------------------------------------------------------------------ the arcane thief (38 x 30 x 28, centre 19,15)

        private static readonly uint Robe = C(72, 40, 118), RobeDark = C(46, 24, 80), RobeLight = C(104, 64, 156);
        private static readonly uint Rune = C(110, 236, 255), RuneDim = C(70, 170, 210), Gold = C(214, 176, 72);
        private static readonly uint Leather = C(96, 62, 34), Boot = C(52, 36, 26), Pants = C(40, 34, 56), Face = C(18, 12, 28), EyeGlow = C(150, 252, 255);
        private static readonly uint Glove = C(60, 52, 80), Blade = C(170, 240, 255), Hilt = C(140, 110, 50);

        private static VoxCanvas Thief() => new VoxCanvas(38, 30, 28);

        public static VoxModel ThiefBody()
        {
            var c = Thief();
            c.Cone(19f, 15f, 6, 12, 5f, 3.8f, Robe);                 // the robe's skirt, flared
            c.Ellipsoid(19f, 15f, 15f, 4.3f, 3.1f, 4.6f, Robe);      // the torso
            c.Box(14, 13, 17, 24, 17, 19, Robe);                      // shoulders
            c.Recolor((x, y, z, col) => col == Robe && y <= 12, RobeDark);
            // Belt with a gold buckle and a pouch; a sash; glowing runes round the hem and down the front.
            c.Recolor((x, y, z, col) => z >= 11 && z <= 12, Leather);
            int fy = FrontY(c, 19, 11);
            if (fy >= 0) { c.Set(19, fy, 11, Gold); c.Set(19, fy, 12, Gold); }
            c.Box(13, 15, 8, 14, 17, 10, Leather); c.Set(13, 16, 10, Gold);
            c.Recolor((x, y, z, col) => col == Robe && z == 6, RobeDark);
            c.Recolor((x, y, z, col) => z == 7 && (col == Robe || col == RobeDark) && (x + y) % 2 == 0, Rune);
            c.Recolor((x, y, z, col) => z == 7 && (col == Robe || col == RobeDark), RuneDim);
            for (int z = 8; z <= 10; z++)
            {
                int y = FrontY(c, 19, z);
                if (y >= 0 && Hash(19, y, z, 51) < 0.7f) c.Set(19, y, z, z % 2 == 0 ? Rune : RuneDim);
            }
            for (int z = 13; z <= 18; z++)
            {
                int x = 23 - (z - 13), y = FrontY(c, x, z);
                if (y >= 0) c.Set(x, y, z, RobeLight);
            }
            return c.ToModel("thief_body");
        }

        public static VoxModel ThiefCape()
        {
            var c = Thief();
            for (int z = 6; z <= 19; z++)
            {
                int half = z < 10 ? 6 : 5;
                for (int x = 19 - half; x < 19 + half; x++)
                {
                    if (z <= 7 && Hash(x, 0, z, 52) < 0.4f) continue; // a ragged hem
                    c.Set(x, 11, z, RobeDark);
                    if (z >= 9) c.Set(x, 12, z, RobeDark);
                }
            }
            c.Recolor((x, y, z, col) => z == 8 && (x % 2 == 0), RuneDim);
            return c.ToModel("thief_cape");
        }

        public static VoxModel ThiefHead()
        {
            var c = Thief();
            c.Ellipsoid(19f, 15.5f, 23.2f, 4f, 4f, 4.2f, Robe);
            c.Line(19f, 13f, 26f, 19f, 11f, 27f, Robe, 0.8f);        // the hood's point, falling back
            c.Recolor((x, y, z, col) => y <= 13, RobeDark);
            // The face in the hood's shadow, two glowing eyes; a mask over the mouth.
            c.Recolor((x, y, z, col) => y >= 18 && Math.Abs(x + 0.5f - 19.5f) <= 2.6f && z >= 21 && z <= 24, Face);
            c.ClearBox(17, 19, 21, 21, 19, 24);
            c.Box(17, 18, 21, 21, 18, 24, Face);
            c.Set(17, 18, 22, EyeGlow); c.Set(21, 18, 22, EyeGlow);
            c.Recolor((x, y, z, col) => y >= 17 && z >= 19 && z <= 20, RobeLight);
            c.Recolor((x, y, z, col) => col == Robe && z == 25 && y >= 17, RuneDim);
            return c.ToModel("thief_head");
        }

        public static VoxModel ThiefLegLeft() => ThiefLeg(16);
        public static VoxModel ThiefLegRight() => ThiefLeg(20);

        private static VoxModel ThiefLeg(int x0)
        {
            var c = Thief();
            c.Box(x0, 14, 4, x0 + 2, 16, 9, Pants);
            c.Box(x0, 14, 0, x0 + 2, 18, 3, Boot);
            c.Box(x0, 14, 3, x0 + 2, 16, 3, Leather);
            return c.ToModel("thief_leg");
        }

        /// <summary>
        /// The arms hold the chest in front of him with both hands (the chest stands at x 11-26, y 18-29, z 8-18, lock
        /// forward): from the shoulders down and forward round its sides, the hands gripping them halfway along.
        /// </summary>
        public static VoxModel ThiefArmLeft() => ThiefArm(left: true);
        public static VoxModel ThiefArmRight() => ThiefArm(left: false);

        private static VoxModel ThiefArm(bool left)
        {
            var c = Thief();
            float sx = left ? 13.5f : 24.5f, ex = left ? 10.5f : 27.5f, hx = left ? 10f : 28f;
            c.Line(sx, 15f, 18f, ex, 19f, 15.5f, Robe, 1f);          // upper arm, down and out round the chest
            c.Line(ex, 19f, 15.5f, hx, 23f, 13.5f, RobeLight, 1f);   // forearm along its side
            int x0 = left ? 9 : 27;
            c.Box(x0, 22, 12, x0 + 1, 25, 14, Glove);                // the hand gripping the side
            c.Recolor((x, y, z, col) => col == Robe && (left ? x <= 11 : x >= 26), RobeDark);
            return c.ToModel(left ? "thief_arm_left" : "thief_arm_right");
        }

        // ------------------------------------------------------------------ the goblin architect (24 x 26 x 21, centre 12,13; scale 0.3)

        private static readonly uint ASkin = C(70, 150, 58), ASkinDark = C(46, 108, 40), Shirt = C(232, 228, 214), Vest = C(120, 80, 48), VestDark = C(86, 56, 32);
        private static readonly uint APants = C(70, 70, 92), Shoe = C(50, 36, 24), Glass = C(176, 224, 236), Frame = C(54, 44, 34), Cap = C(80, 90, 124), CapDark = C(56, 64, 92);
        private static readonly uint Pencil = C(240, 200, 60), Eraser = C(230, 130, 140), Lead = C(50, 50, 50), Steel = C(140, 140, 150), Handle = C(140, 96, 52), Ruler = C(226, 196, 80);
        private static readonly uint Paper = C(232, 216, 164), PaperShade = C(206, 186, 132), PaperEdge = C(170, 146, 96), Ribbon = C(176, 44, 44), AMouth = C(52, 30, 30);

        private static VoxCanvas Architect() => new VoxCanvas(24, 26, 21);

        public static VoxModel ArchitectBody()
        {
            var c = Architect();
            c.Box(8, 11, 5, 15, 14, 10, Shirt);
            c.Recolor((x, y, z, col) => (y == 14 && (x < 11 || x > 12)) || x == 8 || x == 15 || y == 11, Vest);
            c.Set(10, 14, 8, VestDark); c.Set(13, 14, 8, VestDark);                  // buttons
            c.Box(8, 11, 5, 15, 14, 5, VestDark);                                     // the tool belt
            c.Box(9, 15, 8, 9, 15, 10, Pencil); c.Set(9, 15, 10, Lead);               // a pencil in the vest pocket
            c.Box(16, 12, 2, 16, 12, 5, Handle); c.Box(16, 11, 5, 16, 14, 6, Steel);  // a hammer on the right hip
            c.Box(7, 12, 2, 7, 13, 6, Ruler); c.Set(7, 12, 3, Lead); c.Set(7, 12, 5, Lead); // a folding rule on the left
            return c.ToModel("architect_body");
        }

        public static VoxModel ArchitectHead()
        {
            var c = Architect();
            c.Ellipsoid(11.5f, 13f, 14f, 4.6f, 4f, 3.8f, ASkin);
            c.Box(11, 17, 12, 12, 18, 13, ASkin);                         // a long nose
            c.Box(10, 16, 11, 13, 16, 11, AMouth);
            // Round spectacles on the nose.
            foreach (int ex in new[] { 8, 13 })
            {
                c.Box(ex, 17, 13, ex + 2, 17, 16, Frame);
                c.Box(ex + 1, 17, 14, ex + 1, 17, 15, Glass);
                c.Set(ex + 1, 17, 14, Black);
            }
            c.Box(11, 17, 15, 12, 17, 15, Frame);
            // Long pointed ears.
            c.Box(5, 13, 14, 6, 14, 15, ASkin); c.Set(4, 13, 15, ASkin); c.Set(3, 13, 16, ASkinDark);
            c.Box(17, 13, 14, 18, 14, 15, ASkin); c.Set(19, 13, 15, ASkin); c.Set(20, 13, 16, ASkinDark);
            // A flat cap, and a pencil behind the right ear.
            c.Box(9, 11, 18, 14, 15, 18, Cap); c.Box(10, 12, 19, 13, 14, 19, Cap); c.Box(10, 16, 18, 13, 17, 18, CapDark);
            c.Line(16f, 11f, 16f, 17f, 15f, 17f, Pencil); c.Set(16, 11, 16, Eraser);
            c.Recolor((x, y, z, col) => col == ASkin && z <= 11, ASkinDark);
            return c.ToModel("architect_head");
        }

        public static VoxModel ArchitectLegLeft() => ArchitectLeg(9);
        public static VoxModel ArchitectLegRight() => ArchitectLeg(13);

        private static VoxModel ArchitectLeg(int x0)
        {
            var c = Architect();
            c.Box(x0, 12, 1, x0 + 1, 13, 4, APants);
            c.Box(x0, 12, 0, x0 + 1, 15, 0, Shoe); c.Set(x0, 16, 1, Shoe);            // pointy shoes
            return c.ToModel("architect_leg");
        }

        /// <summary>The left arm; its hand holds the blueprint (a part of its own).</summary>
        public static VoxModel ArchitectArmLeft()
        {
            var c = Architect();
            c.Box(6, 12, 6, 7, 13, 10, Shirt);
            c.Box(6, 12, 6, 7, 13, 6, Vest);
            c.Box(5, 12, 6, 7, 14, 7, ASkin);                                         // the hand round the roll
            return c.ToModel("architect_arm_left");
        }

        /// <summary>The right arm with a wooden set square.</summary>
        public static VoxModel ArchitectArmRight()
        {
            var c = Architect();
            c.Box(16, 12, 6, 17, 13, 10, Shirt);
            c.Box(16, 12, 5, 17, 13, 5, ASkin);
            c.Line(17f, 13f, 4f, 17f, 19f, 4f, Ruler);
            c.Line(17f, 13f, 4f, 17f, 13f, 9f, Ruler);
            c.Line(17f, 13f, 9f, 17f, 19f, 4f, Ruler);
            return c.ToModel("architect_arm_right");
        }

        /// <summary>The rolled-up blueprint (papyrus, tied with a red ribbon), held along y in the left hand: x 4-6, z 6-9.</summary>
        public static VoxModel Blueprint()
        {
            var c = Architect();
            const float cx = 5.5f, cz = 8f, r = 1.6f;
            for (int y = 7; y <= 18; y++)
                for (int x = 3; x <= 7; x++)
                    for (int z = 6; z <= 10; z++)
                    {
                        float d = (float)Math.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (z + 0.5f - cz) * (z + 0.5f - cz));
                        if (d > r) continue;
                        uint col = y == 7 || y == 18 ? (d < 0.8f ? PaperShade : PaperEdge) : (z + 0.5f < cz - 0.5f ? PaperShade : Paper);
                        if (y == 12 || y == 13) col = Ribbon;
                        c.Set(x, y, z, col);
                    }
            c.Set(5, 18, 9, Paper); c.Set(6, 19, 8, PaperShade); // the loose end of the sheet curling out
            return c.ToModel("blueprint");
        }

        // ------------------------------------------------------------------ table and composites

        public static readonly Dictionary<string, Func<VoxModel>> Parts = new Dictionary<string, Func<VoxModel>>(StringComparer.OrdinalIgnoreCase)
        {
            { "monsters/treasure_troll/body", TrollBody },
            { "monsters/treasure_troll/head", TrollHead },
            { "monsters/treasure_troll/arm_left", TrollArmLeft },
            { "monsters/treasure_troll/arm_right", TrollArmRight },
            { "monsters/treasure_troll/leg_left", TrollLegLeft },
            { "monsters/treasure_troll/leg_right", TrollLegRight },
            { "monsters/treasure_troll/club", TrollClub },
            { "monsters/treasure_turtle/body", TurtleBody },
            { "monsters/treasure_turtle/head", TurtleHead },
            { "monsters/treasure_turtle/leg_fl", TurtleLegFrontLeft },
            { "monsters/treasure_turtle/leg_fr", TurtleLegFrontRight },
            { "monsters/treasure_turtle/leg_bl", TurtleLegBackLeft },
            { "monsters/treasure_turtle/leg_br", TurtleLegBackRight },
            { "monsters/treasure_turtle/tail", TurtleTail },
            { "monsters/arcane_thief/body", ThiefBody },
            { "monsters/arcane_thief/cape", ThiefCape },
            { "monsters/arcane_thief/head", ThiefHead },
            { "monsters/arcane_thief/leg_left", ThiefLegLeft },
            { "monsters/arcane_thief/leg_right", ThiefLegRight },
            { "monsters/arcane_thief/arm_left", ThiefArmLeft },
            { "monsters/arcane_thief/arm_right", ThiefArmRight },
            { "monsters/architect/body", ArchitectBody },
            { "monsters/architect/head", ArchitectHead },
            { "monsters/architect/leg_left", ArchitectLegLeft },
            { "monsters/architect/leg_right", ArchitectLegRight },
            { "monsters/architect/arm_left", ArchitectArmLeft },
            { "monsters/architect/arm_right", ArchitectArmRight },
            { "monsters/architect/blueprint", Blueprint },
        };

        /// <summary>Where the chest stands in each creature's grid: its minimum corner and quarter turns for Paste (see the game rig).</summary>
        public static readonly Dictionary<string, (int x, int y, int z, int turns)> ChestAt = new Dictionary<string, (int, int, int, int)>
        {
            { "treasure_troll", (7, 0, 9, 3) },    // on its back, long side across, lock facing back
            { "treasure_turtle", (7, 12, 12, 0) }, // on the frame, long side along, lock facing right
            { "arcane_thief", (11, 18, 8, 1) },    // held in front with both hands, long side across, lock forward
        };

        /// <summary>Each creature assembled at rest (all its parts, the vanilla chest where it carries it), for previews.</summary>
        public static IEnumerable<(string name, VoxModel model)> Composites()
        {
            VoxModel chest = VoxFile.Read(Path.Combine(AscensionRecipes.VoxelsRoot, "TreasureChest", "TreasureChest_TreasureChest_default.vox"))[0];
            foreach (string creature in new[] { "treasure_troll", "treasure_turtle", "arcane_thief", "architect" })
            {
                VoxCanvas all = null;
                foreach (var kv in Parts)
                {
                    if (!kv.Key.StartsWith("monsters/" + creature + "/")) continue;
                    VoxModel m = kv.Value();
                    if (all == null) all = new VoxCanvas(m.SizeX, m.SizeY, m.SizeZ);
                    all.Paste(m, 0, 0, 0);
                }
                if (ChestAt.TryGetValue(creature, out var at)) all.Paste(chest, at.x, at.y, at.z, at.turns);
                yield return (creature, all.ToModel(creature));
            }
        }
    }
}
