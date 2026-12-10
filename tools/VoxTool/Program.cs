using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TreasureRun.Vox;

namespace VoxTool
{
    /// <summary>
    /// Command line voxel tooling for Treasure Run.
    ///   extract &lt;rippedAssetsDir&gt; &lt;outDir&gt; [--filter text] [--scene SceneName] [--no-preview]
    ///       Converts vanilla models (prefabs, optionally a scene) to .vox + .json sidecar + preview .png.
    ///   preview &lt;file.vox&gt; [out.png] [--game]   Renders an isometric front/back preview (--game: one large view from the
    ///       in-game camera's side).
    ///   info &lt;file.vox&gt;                  Prints size, voxel count and colours.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                if (args.Length == 0) return Usage();
                switch (args[0].ToLowerInvariant())
                {
                    case "extract": return Extract(args.Skip(1).ToArray());
                    case "preview": return PreviewCmd(args.Skip(1).ToArray());
                    case "info": return Info(args.Skip(1).ToArray());
                    case "diff": return Diff(args.Skip(1).ToArray());
                    case "slices": return Slices(args.Skip(1).ToArray());
                    case "build": return Build(args.Skip(1).ToArray());
                    case "compose": return Compose(args.Skip(1).ToArray());
                    case "morph":
                        VoxTool.Recipes.AscensionRecipes.VoxelsRoot = Path.GetFullPath(Path.Combine(args[1], "..", "..", "Voxels"));
                        VoxTool.Recipes.AcceleratorMorph.Write(args[1], args.Length > 2 ? args[2] : null);
                        return 0;
                    default: return Usage();
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
        }

        private static int Usage()
        {
            Console.WriteLine("VoxTool extract <rippedAssetsDir> <outDir> [--filter text] [--scene SceneName] [--no-preview]");
            Console.WriteLine("VoxTool preview <file.vox> [out.png]");
            Console.WriteLine("VoxTool info <file.vox>");
            Console.WriteLine("VoxTool diff <a.vox> <b.vox>   (voxels added, removed or recoloured from a to b; 0 when a recipe reproduces a hand-edited model)");
            return 2;
        }

        private static string Option(string[] args, string name) =>
            Array.IndexOf(args, name) is int i && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;

        private static int Extract(string[] args)
        {
            if (args.Length < 2) return Usage();
            string assetsDir = args[0], outDir = args[1];
            string filter = Option(args, "--filter");
            string scene = Option(args, "--scene");
            bool preview = !args.Contains("--no-preview");

            var assets = new UnityAssets(assetsDir);
            var sources = new List<(string label, string file)>();
            if (scene != null) sources.Add((scene, Path.Combine(assetsDir, "Scenes", scene + ".unity")));
            else
                foreach (string prefab in Directory.EnumerateFiles(Path.Combine(assetsDir, "GameObject"), "*.prefab"))
                    sources.Add((Path.GetFileNameWithoutExtension(prefab), prefab));

            int written = 0, failed = 0;
            var meshCache = new Dictionary<string, MeshData>();
            foreach (var (label, file) in sources)
            {
                List<RendererRef> renderers = assets.ReadRenderers(file);
                foreach (RendererRef r in renderers)
                {
                    string fullPath = scene != null ? $"{label}:{r.Path}" : r.Path;
                    if (filter != null && fullPath.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    string meshPath = assets.PathOf(r.MeshGuid);
                    if (meshPath == null || !meshPath.EndsWith(".asset")) continue; // built-in meshes (cube, quad...)
                    try
                    {
                        if (!meshCache.TryGetValue(meshPath, out MeshData mesh)) meshCache[meshPath] = mesh = UnityAssets.ReadMesh(meshPath);
                        string texPath = assets.MainTexturePath(r.MaterialGuid);
                        Image palette = texPath != null && texPath.EndsWith(".png") ? Image.LoadPng(texPath) : null;

                        string name = Sanitize(r.Path.Replace('/', '_'));
                        var result = Voxelizer.Convert(mesh, palette, name);
                        string dir = Path.Combine(outDir, Sanitize(label));
                        Directory.CreateDirectory(dir);
                        string basePath = Path.Combine(dir, name);

                        VoxFile.Write(basePath + ".vox", result.Model);
                        File.WriteAllText(basePath + ".json", Json(result.VoxelSize, result.Origin, fullPath));
                        if (preview) Preview.Render(result.Model).SavePng(basePath + ".png");

                        Console.WriteLine($"{fullPath,-70} {result.Model.SizeX}x{result.Model.SizeY}x{result.Model.SizeZ} @ {result.VoxelSize}" +
                                          $"{(palette == null ? "  [no texture]" : "")}{(result.Conflicts > 0 ? $"  [{result.Conflicts} colour conflicts]" : "")}");
                        written++;
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"{fullPath,-70} FAILED: {e.Message}");
                        failed++;
                    }
                }
            }
            Console.WriteLine($"Done: {written} models written, {failed} failed.");
            return failed > 0 && written == 0 ? 1 : 0;
        }

        private static int PreviewCmd(string[] args)
        {
            if (args.Length < 1) return Usage();
            List<VoxModel> models = VoxFile.Read(args[0]);
            bool game = args.Contains("--game");
            args = args.Where(a => a != "--game").ToArray();
            string outPath = args.Length > 1 ? args[1] : Path.ChangeExtension(args[0], ".png");
            (game ? Preview.RenderGame(models[0]) : Preview.Render(models[0])).SavePng(outPath);
            Console.WriteLine($"Preview written: {outPath}{(models.Count > 1 ? $" (first of {models.Count} models)" : "")}");
            return 0;
        }

        /// <summary>Procedural models: recipe name -> generator (see Recipes/).</summary>
        private static readonly Dictionary<string, Func<VoxModel>> RecipeTable = new Dictionary<string, Func<VoxModel>>(StringComparer.OrdinalIgnoreCase)
        {
            { "castles/castle_town", VoxTool.Recipes.CastleRecipes.CastleTown },
            { "castles/arcane_spire", VoxTool.Recipes.CastleRecipes.ArcaneSpire },
            { "castles/arcane_spire_crystal", VoxTool.Recipes.CastleRecipes.ArcaneCrystal },
            { "castles/gilded_vault", VoxTool.Recipes.CastleRecipes2.GildedVault },
            { "castles/siege_workshop", VoxTool.Recipes.CastleRecipes2.SiegeWorkshop },
            { "castles/siege_cannon", VoxTool.Recipes.CastleRecipes2.SiegeCannon },
            { "castles/siege_ball", VoxTool.Recipes.CastleRecipes2.SiegeBall },
            { "castles/siege_wall_cannon", VoxTool.Recipes.CastleRecipes2.SiegeWallCannon },
            { "castles/siege_catapult", VoxTool.Recipes.CastleRecipes2.SiegeCatapult },
            { "castles/siege_catapult_arm", VoxTool.Recipes.CastleRecipes2.SiegeCatapultArm },
            { "castles/necropolis", VoxTool.Recipes.CastleRecipes2.Necropolis },
            { "castles/druid_grove", VoxTool.Recipes.CastleRecipes2.DruidGrove },
            { "castles/colosseum", VoxTool.Recipes.CastleRecipes2.Colosseum },
            { "castles/crows_nest", VoxTool.Recipes.CastleRecipes2.CrowsNest },
            { "castles/glass_fortress", VoxTool.Recipes.CastleRecipes2.GlassFortress },
            { "planes/strike_fighter", VoxTool.Recipes.PlaneRecipes.StrikeFighter },
            { "planes/carpet_bomber", VoxTool.Recipes.PlaneRecipes.CarpetBomber },
            { "planes/propeller", VoxTool.Recipes.PlaneRecipes.Propeller },
            { "planes/bomb", VoxTool.Recipes.PlaneRecipes.Bomb },
            { "planes/war_blimp", VoxTool.Recipes.PlaneRecipes.WarBlimp },
            { "planes/gatling_mount", VoxTool.Recipes.PlaneRecipes.GatlingMount },
            { "planes/gatling_barrels", VoxTool.Recipes.PlaneRecipes.GatlingBarrels },
            { "pois/lightning_pole", VoxTool.Recipes.PoiRecipes.LightningPole },
            { "pois/soul_urn", VoxTool.Recipes.PoiRecipes.SoulUrn },
            { "pois/wizard_tower", VoxTool.Recipes.WizardRecipes.Tower },
            { "pois/wizard/chimney_ring", VoxTool.Recipes.WizardRecipes.ChimneyRing },
            { "pois/wizard/chimney_rune", VoxTool.Recipes.WizardRecipes.ChimneyRune },
            { "pois/wizard/chimney_crown", VoxTool.Recipes.WizardRecipes.ChimneyCrown },
            { "pois/wizard/strap", VoxTool.Recipes.WizardRecipes.Strap },
            { "pois/wizard/rod", VoxTool.Recipes.WizardRecipes.Rod },
            { "pois/wizard/ice_balcony", VoxTool.Recipes.WizardRecipes.IceBalcony },
            { "pois/wizard/ice_crystal", VoxTool.Recipes.WizardRecipes.IceCrystal },
            { "pois/wizard/anemometer_arm", VoxTool.Recipes.WizardRecipes.AnemometerArm },
            { "pois/wizard/anemometer_rotor", VoxTool.Recipes.WizardRecipes.AnemometerRotor },
            { "pois/wizard/lantern_arm", VoxTool.Recipes.WizardRecipes.LanternArm },
            { "pois/wizard/lantern", VoxTool.Recipes.WizardRecipes.Lantern },
            { "pois/wizard/alembic", VoxTool.Recipes.WizardRecipes.Alembic },
            { "pois/wizard/alembic_rings", VoxTool.Recipes.WizardRecipes.AlembicRings },
            { "pois/lizard_nest", VoxTool.Recipes.LizardRecipes.Nest },
            { "pois/lizard_nest_hatched", VoxTool.Recipes.LizardRecipes.NestHatched },
            { "pois/lizard/body", VoxTool.Recipes.LizardRecipes.LizardBody },
            { "pois/lizard/head", VoxTool.Recipes.LizardRecipes.LizardHead },
            { "pois/lizard/tail1", VoxTool.Recipes.LizardRecipes.LizardTail1 },
            { "pois/lizard/tail2", VoxTool.Recipes.LizardRecipes.LizardTail2 },
            { "pois/lizard/tail3", VoxTool.Recipes.LizardRecipes.LizardTail3 },
            { "pois/lizard/leg_right", VoxTool.Recipes.LizardRecipes.LizardLegRight },
            { "pois/lizard/leg_left", VoxTool.Recipes.LizardRecipes.LizardLegLeft },
            { "pois/hatchling/head", VoxTool.Recipes.LizardRecipes.HatchlingHead },
            { "pois/hatchling/body1", VoxTool.Recipes.LizardRecipes.HatchlingBody1 },
            { "pois/hatchling/body2", VoxTool.Recipes.LizardRecipes.HatchlingBody2 },
            { "pois/hatchling/body3", VoxTool.Recipes.LizardRecipes.HatchlingBody3 },
            { "pois/hatchling/fin", VoxTool.Recipes.LizardRecipes.HatchlingFin },
            { "pois/laboratory", VoxTool.Recipes.LabRecipes.Laboratory },
            { "pois/laboratory_active", VoxTool.Recipes.LabRecipes.LaboratoryActive },
            { "pois/blood_ritual/circle", VoxTool.Recipes.BloodRecipes.Circle },
            { "pois/blood_ritual/seal", VoxTool.Recipes.BloodRecipes.Seal },
            { "pois/blood_ritual/pillar_7", VoxTool.Recipes.BloodRecipes.Pillar7 },
            { "pois/blood_ritual/pillar_7_lit", VoxTool.Recipes.BloodRecipes.Pillar7Lit },
            { "pois/blood_ritual/pillar_11", VoxTool.Recipes.BloodRecipes.Pillar11 },
            { "pois/blood_ritual/pillar_11_lit", VoxTool.Recipes.BloodRecipes.Pillar11Lit },
            { "pois/blood_ritual/pillar_14", VoxTool.Recipes.BloodRecipes.Pillar14 },
            { "pois/blood_ritual/pillar_14_lit", VoxTool.Recipes.BloodRecipes.Pillar14Lit },
            { "pois/blood_ritual/spike_small", VoxTool.Recipes.BloodRecipes.SpikeSmall },
            { "pois/blood_ritual/spike_medium", VoxTool.Recipes.BloodRecipes.SpikeMedium },
            { "pois/blood_ritual/spike_large", VoxTool.Recipes.BloodRecipes.SpikeLarge },
            { "pois/blood_ritual/lance", VoxTool.Recipes.BloodRecipes.Lance },
            { "pois/blood_ritual/comet", VoxTool.Recipes.BloodRecipes.Comet },
            { "pois/blood_ritual/icicle", VoxTool.Recipes.BloodRecipes.Icicle },
            { "pois/blood_ritual/whirl", VoxTool.Recipes.BloodRecipes.Whirl },
            { "pois/blood_ritual/flask", VoxTool.Recipes.BloodRecipes.Flask },
            { "pois/blood_ritual/thorn", VoxTool.Recipes.BloodRecipes.Thorn },
            { "pois/blood_ritual/boulder", VoxTool.Recipes.BloodRecipes.Boulder },
            { "pois/blood_ritual/blade", VoxTool.Recipes.BloodRecipes.Blade },
            { "pois/blood_ritual/raven", VoxTool.Recipes.BloodRecipes.Raven },
            { "pois/blood_ritual/raven_wing", VoxTool.Recipes.BloodRecipes.RavenWing },
            { "pois/merchant/normal_wagon", VoxTool.Recipes.MerchantRecipes.NormalWagon },
            { "pois/merchant/normal_awning", VoxTool.Recipes.MerchantRecipes.NormalAwning },
            { "pois/merchant/normal_shutter", VoxTool.Recipes.MerchantRecipes.NormalShutter },
            { "pois/merchant/legendary_wagon", VoxTool.Recipes.MerchantRecipes.LegendaryWagon },
            { "pois/merchant/legendary_awning", VoxTool.Recipes.MerchantRecipes.LegendaryAwning },
            { "pois/merchant/legendary_shutter", VoxTool.Recipes.MerchantRecipes.LegendaryShutter },
            { "pois/merchant/ascension_wagon", VoxTool.Recipes.MerchantRecipes.AscensionWagon },
            { "pois/merchant/ascension_awning", VoxTool.Recipes.MerchantRecipes.AscensionAwning },
            { "pois/merchant/ascension_shutter", VoxTool.Recipes.MerchantRecipes.AscensionShutter },
        };

        /// <summary>build &lt;modelsDir&gt; [recipe|all]: writes &lt;modelsDir&gt;/&lt;recipe&gt;.vox and a preview .png next to it.</summary>
        private static int Build(string[] args)
        {
            if (args.Length < 1) return Usage();
            string modelsDir = args[0];
            string which = args.Length > 1 ? args[1] : "all";
            VoxTool.Recipes.AscensionRecipes.VoxelsRoot = Path.GetFullPath(Path.Combine(modelsDir, "..", "..", "Voxels"));
            foreach (var (name, recipe) in VoxTool.Recipes.AscensionRecipes.All())
                if (!RecipeTable.ContainsKey(name)) RecipeTable[name] = recipe;
            foreach (var kv in VoxTool.Recipes.BearerRecipes.Parts)
                if (!RecipeTable.ContainsKey(kv.Key)) RecipeTable[kv.Key] = kv.Value;
            foreach (var kv in RecipeTable)
            {
                if (which != "all" && !kv.Key.StartsWith(which, StringComparison.OrdinalIgnoreCase)) continue;
                VoxModel m = kv.Value();
                string path = Path.Combine(modelsDir, kv.Key.Replace('/', Path.DirectorySeparatorChar) + ".vox");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                VoxFile.Write(path, m);
                Preview.Render(m).SavePng(Path.ChangeExtension(path, ".png"));
                // Tower ascension models reuse the vanilla origin, so they can replace the vanilla mesh in place.
                if (VoxTool.Recipes.AscensionRecipes.VanillaSidecars.TryGetValue(kv.Key, out string vanilla))
                {
                    string src = Path.Combine(VoxTool.Recipes.AscensionRecipes.VoxelsRoot, vanilla + ".json");
                    string json = File.ReadAllText(src).Replace("\"Source\": \"", "\"Source\": \"ascension of ");
                    File.WriteAllText(Path.ChangeExtension(path, ".json"), json);
                }
                Console.WriteLine($"{kv.Key,-30} {m.SizeX}x{m.SizeY}x{m.SizeZ}, {m.CountFilled()} voxels -> {path}");
            }
            // The Particle Accelerator's capacitor ⇄ core transformation is computed from its finished models.
            if (which == "all" || "ascensions/particle/".StartsWith(which, StringComparison.OrdinalIgnoreCase) || which.StartsWith("ascensions/particle", StringComparison.OrdinalIgnoreCase))
                VoxTool.Recipes.AcceleratorMorph.Write(modelsDir);
            return 0;
        }

        /// <summary>compose &lt;outDir&gt; [voxelsRoot]: the bearer monsters assembled with the chest, as .vox and previews (not shipped).</summary>
        private static int Compose(string[] args)
        {
            if (args.Length < 1) return Usage();
            Directory.CreateDirectory(args[0]);
            VoxTool.Recipes.AscensionRecipes.VoxelsRoot = args.Length > 1 ? args[1] : Path.GetFullPath(Path.Combine("..", "..", "..", "Voxels"));
            foreach (var (name, m) in VoxTool.Recipes.BearerRecipes.Composites())
            {
                string path = Path.Combine(args[0], name + ".vox");
                VoxFile.Write(path, m);
                Preview.Render(m).SavePng(Path.ChangeExtension(path, ".png"));
                Preview.RenderGame(m).SavePng(Path.Combine(args[0], name + "_game.png"));
                Console.WriteLine($"{name,-20} {m.SizeX}x{m.SizeY}x{m.SizeZ} -> {path}");
            }
            return 0;
        }

        /// <summary>slices &lt;file.vox&gt; [z0] [z1]: prints each z layer as text (x right, y up; letters = palette slots).</summary>
        private static int Slices(string[] args)
        {
            if (args.Length < 1) return Usage();
            VoxModel m = VoxFile.Read(args[0])[0];
            int z0 = args.Length > 1 ? int.Parse(args[1]) : 0, z1 = args.Length > 2 ? int.Parse(args[2]) : m.SizeZ - 1;
            var letters = new Dictionary<byte, char>();
            const string alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            for (int z = Math.Min(z1, m.SizeZ - 1); z >= Math.Max(0, z0); z--)
            {
                Console.WriteLine($"z={z}");
                for (int y = m.SizeY - 1; y >= 0; y--)
                {
                    var sb = new StringBuilder($"{y,3} ");
                    for (int x = 0; x < m.SizeX; x++)
                    {
                        byte b = m.Voxels[x, y, z];
                        if (b == 0) { sb.Append('.'); continue; }
                        if (!letters.TryGetValue(b, out char ch)) letters[b] = ch = alphabet[letters.Count % alphabet.Length];
                        sb.Append(ch);
                    }
                    Console.WriteLine(sb);
                }
            }
            foreach (var kv in letters)
            {
                uint c = m.Palette[kv.Key];
                Console.WriteLine($"{kv.Value} = rgb({c & 0xFF},{(c >> 8) & 0xFF},{(c >> 16) & 0xFF})");
            }
            return 0;
        }

        private static int Info(string[] args)
        {
            if (args.Length < 1) return Usage();
            foreach (VoxModel m in VoxFile.Read(args[0]))
            {
                var used = new HashSet<byte>();
                foreach (byte b in m.Voxels) if (b != 0) used.Add(b);
                Console.WriteLine($"{m.Name}: {m.SizeX}x{m.SizeY}x{m.SizeZ}, {m.CountFilled()} voxels, {used.Count} colours");
            }
            return 0;
        }

        /// <summary>
        /// Voxel by voxel comparison of two models (by colour, so palette order doesn't matter): what b adds, removes or
        /// recolours against a. After a model was edited by hand, change its recipe until this prints no differences.
        /// </summary>
        private static int Diff(string[] args)
        {
            if (args.Length < 2) return Usage();
            VoxModel a = VoxFile.Read(args[0])[0], b = VoxFile.Read(args[1])[0];
            Console.WriteLine($"sizes {a.SizeX}x{a.SizeY}x{a.SizeZ} / {b.SizeX}x{b.SizeY}x{b.SizeZ}, voxels {a.CountFilled()} / {b.CountFilled()}");
            string Rgb(VoxModel m, byte i) { uint c = m.Palette[i]; return $"rgb({c & 0xFF},{(c >> 8) & 0xFF},{(c >> 16) & 0xFF})"; }
            int sx = Math.Max(a.SizeX, b.SizeX), sy = Math.Max(a.SizeY, b.SizeY), sz = Math.Max(a.SizeZ, b.SizeZ);
            int added = 0, removed = 0, recoloured = 0;
            for (int z = 0; z < sz; z++)
                for (int y = 0; y < sy; y++)
                    for (int x = 0; x < sx; x++)
                    {
                        byte ca = a.Get(x, y, z), cb = b.Get(x, y, z);
                        if (ca == 0 && cb == 0) continue;
                        if (ca == 0) { added++; Console.WriteLine($"+ {x},{y},{z} {Rgb(b, cb)}"); }
                        else if (cb == 0) { removed++; Console.WriteLine($"- {x},{y},{z} {Rgb(a, ca)}"); }
                        else if (Rgb(a, ca) != Rgb(b, cb)) { recoloured++; Console.WriteLine($"~ {x},{y},{z} {Rgb(a, ca)} -> {Rgb(b, cb)}"); }
                    }
            Console.WriteLine($"{added} added, {removed} removed, {recoloured} recoloured");
            return added + removed + recoloured == 0 ? 0 : 1;
        }

        private static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(Path.GetInvalidFileNameChars().Contains(c) || c == ':' ? '_' : c);
            return sb.ToString();
        }

        private static string Json(float voxelSize, float[] origin, string source)
        {
            string F(float f) => f.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
            return "{\n" +
                   $"  \"VoxelSize\": {F(voxelSize)},\n" +
                   $"  \"Origin\": [{F(origin[0])}, {F(origin[1])}, {F(origin[2])}],\n" +
                   $"  \"Source\": \"{source.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"\n" +
                   "}\n";
        }
    }
}
