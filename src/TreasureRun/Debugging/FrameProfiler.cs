using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Where the frame time goes (dev console <c>perf start | report | stop</c>). Patches every Update, FixedUpdate and
    /// LateUpdate of the game's and the mod's MonoBehaviours (plus a few hot methods such as Tower.DetectEnemies) with a
    /// timing prefix and postfix, and keeps the frame time, the fixed steps and the number of towers and monsters. Times
    /// are inclusive (a method calling another counts both). Not patched until started; <c>stop</c> removes the patches.
    /// </summary>
    internal static class FrameProfiler
    {
        private sealed class Stat { public string Name; public long Ticks; public long Calls; public long FrameTicks; }

        private static Harmony harmony;
        private static readonly Dictionary<MethodBase, Stat> stats = new Dictionary<MethodBase, Stat>();
        private static Sampler sampler;
        public static bool Running => harmony != null;

        /// <summary>Extra methods worth timing besides the Unity messages (vanilla hot paths).</summary>
        private static IEnumerable<MethodBase> Extra()
        {
            yield return AccessTools.Method(typeof(Tower), "DetectEnemies");
            yield return AccessTools.Method(typeof(Tower), "SelectEnemy");
            yield return AccessTools.Method(typeof(Tower), "GainXP");
            yield return AccessTools.Method(typeof(Enemy), nameof(Enemy.TakeDamage));
            yield return AccessTools.Method(typeof(SpawnManager), "SpawnEnemy");
            yield return AccessTools.Method(typeof(TeslaCoil), "Fire");
            yield return AccessTools.Method(typeof(VampireLair), "Fire");
            yield return AccessTools.Method(typeof(Landmine), "FixedUpdate");
        }

        public static string Start()
        {
            if (Running) Stop();
            harmony = new Harmony(Plugin.Guid + ".profiler");
            var pre = new HarmonyMethod(AccessTools.Method(typeof(FrameProfiler), nameof(Pre))) { priority = Priority.First };
            var post = new HarmonyMethod(AccessTools.Method(typeof(FrameProfiler), nameof(Post))) { priority = Priority.Last };
            var targets = new HashSet<MethodBase>();
            foreach (Assembly asm in new[] { typeof(Tower).Assembly, typeof(Plugin).Assembly })
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (Type t in types)
                {
                    if (!typeof(MonoBehaviour).IsAssignableFrom(t) || t.IsGenericTypeDefinition || t == typeof(Sampler)) continue;
                    foreach (string name in new[] { "Update", "FixedUpdate", "LateUpdate" })
                    {
                        MethodInfo m = t.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                        if (m != null && !m.IsAbstract && m.GetMethodBody() != null) targets.Add(m);
                    }
                }
            }
            foreach (MethodBase m in Extra()) if (m != null) targets.Add(m);
            int ok = 0, failed = 0;
            stats.Clear();
            foreach (MethodBase m in targets)
            {
                try
                {
                    stats[m] = new Stat { Name = m.DeclaringType.Name + "." + m.Name };
                    harmony.Patch(m, prefix: pre, postfix: post);
                    ok++;
                }
                catch (Exception e) { failed++; Plugin.Log.LogWarning($"Profiler: {m.DeclaringType?.Name}.{m.Name} not patched ({e.Message})"); }
            }
            sampler = new GameObject("TR_FrameProfiler").AddComponent<Sampler>();
            // Uncapped while profiling: the frame time then shows the real cost, not the wait for the next screen refresh.
            savedVSync = QualitySettings.vSyncCount;
            savedFrameRate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            StartRecorders();
            UnityEngine.Object.DontDestroyOnLoad(sampler.gameObject);
            return $"Profiling {ok} methods ({failed} failed). 'perf report' prints the results so far, 'perf stop' removes the patches.";
        }

        public static void Stop()
        {
            if (harmony != null)
            {
                QualitySettings.vSyncCount = savedVSync;
                Application.targetFrameRate = savedFrameRate;
            }
            harmony?.UnpatchSelf();
            harmony = null;
            foreach (var r in recorders) r.Recorder.Dispose();
            recorders.Clear();
            if (sampler != null) UnityEngine.Object.Destroy(sampler.gameObject);
            sampler = null;
        }

        /// <summary>Clears the counters (keeps profiling), e.g. once the scene to measure is set up.</summary>
        public static void Reset()
        {
            foreach (Stat s in stats.Values) { s.Ticks = 0; s.Calls = 0; }
            foreach (var r in recorders) { r.Sum = 0; r.Frames = 0; }
            hitches.Clear();
            sampler?.Clear();
        }

        private static int savedVSync, savedFrameRate;

        private sealed class Marker { public string Name; public Unity.Profiling.ProfilerRecorder Recorder; public double Sum; public int Frames; }
        private static readonly List<Marker> recorders = new List<Marker>();

        /// <summary>
        /// Unity's own timings where the player build offers them (release players expose few; invalid ones are left out):
        /// the whole frame, scripts, physics, rendering, waiting for the GPU, garbage collection.
        /// </summary>
        private static void StartRecorders()
        {
            var markers = new (Unity.Profiling.ProfilerCategory cat, string name)[]
            {
                (Unity.Profiling.ProfilerCategory.Internal, "Main Thread"),
                (Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop"),
                (Unity.Profiling.ProfilerCategory.Scripts, "BehaviourUpdate"),
                (Unity.Profiling.ProfilerCategory.Scripts, "FixedBehaviourUpdate"),
                (Unity.Profiling.ProfilerCategory.Physics, "Physics.Simulate"),
                (Unity.Profiling.ProfilerCategory.Physics, "Physics.Processing"),
                (Unity.Profiling.ProfilerCategory.Physics, "Physics.SyncColliderTransform"),
                (Unity.Profiling.ProfilerCategory.Physics, "Physics.SyncRigidbodyTransform"),
                (Unity.Profiling.ProfilerCategory.Render, "Camera.Render"),
                (Unity.Profiling.ProfilerCategory.Render, "Render Thread"),
                (Unity.Profiling.ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread"),
                (Unity.Profiling.ProfilerCategory.Render, "Batches Count"),
                (Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count"),
                (Unity.Profiling.ProfilerCategory.Render, "Triangles Count"),
                (Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"),
                (Unity.Profiling.ProfilerCategory.Internal, "GC.Collect"),
                (Unity.Profiling.ProfilerCategory.Scripts, "Canvas.SendWillRenderCanvases"),
                (Unity.Profiling.ProfilerCategory.Internal, "ParticleSystem.Update"),
            };
            foreach (var (cat, name) in markers)
            {
                try
                {
                    var r = Unity.Profiling.ProfilerRecorder.StartNew(cat, name);
                    recorders.Add(new Marker { Name = name, Recorder = r });
                }
                catch (Exception e) { Plugin.Log.LogInfo($"Profiler: no recorder for {name} ({e.Message})"); }
            }
        }

        /// <summary>Slow frames (over 30 ms): their time and the methods that took most of it.</summary>
        private static readonly List<string> hitches = new List<string>();

        /// <summary>Called by the sampler at the start of each frame with the last frame's time.</summary>
        private static void EndFrame(float lastMs, int frame)
        {
            if (lastMs > 30f && hitches.Count < 12)
            {
                double toMs = 1000.0 / Stopwatch.Frequency;
                string top = string.Join(", ", stats.Values.Where(x => x.FrameTicks > 0).OrderByDescending(x => x.FrameTicks).Take(4)
                    .Select(x => $"{x.Name} {x.FrameTicks * toMs:0.0}"));
                hitches.Add($"#perf hitch frame {frame}: {lastMs:0} ms; scripts: {top}; monsters {SpawnManager.instance?.currentEnemies.Count}");
            }
            foreach (Stat x in stats.Values) x.FrameTicks = 0;
        }

        /// <summary>Called every frame by the sampler: adds the last frame's value of each valid recorder.</summary>
        private static void SampleRecorders()
        {
            foreach (Marker m in recorders)
                if (m.Recorder.Valid && m.Recorder.Count > 0) { m.Sum += m.Recorder.LastValue; m.Frames++; }
        }

        private static void Pre(out long __state) => __state = Stopwatch.GetTimestamp();

        private static void Post(long __state, MethodBase __originalMethod)
        {
            if (stats.TryGetValue(__originalMethod, out Stat s)) { long d = Stopwatch.GetTimestamp() - __state; s.Ticks += d; s.FrameTicks += d; s.Calls++; }
        }

        public static string Report(int top = 30)
        {
            if (sampler == null || sampler.Frames == 0) return "Nothing sampled yet ('perf start').";
            double toMs = 1000.0 / Stopwatch.Frequency;
            int frames = sampler.Frames;
            var lines = new List<string>
            {
                $"#perf {frames} frames in {sampler.Seconds:0.0} s: {1000.0 * sampler.Seconds / frames:0.00} ms a frame ({frames / Math.Max(0.001, sampler.Seconds):0} fps), " +
                $"{(double)sampler.FixedSteps / frames:0.0} physics steps a frame, speed {Time.timeScale:0.##}, " +
                $"towers {sampler.Towers / (double)frames:0}, monsters {sampler.Enemies / (double)frames:0} (max {sampler.MaxEnemies})",
                $"#perf {"method",-44} {"ms/frame",9} {"calls/frame",12} {"us/call",9}",
            };
            foreach (Stat s in stats.Values.Where(s => s.Calls > 0).OrderByDescending(s => s.Ticks).Take(top))
                lines.Add($"#perf {s.Name,-44} {s.Ticks * toMs / frames,9:0.000} {(double)s.Calls / frames,12:0.0} {s.Ticks * toMs * 1000.0 / s.Calls,9:0.0}");
            var sorted = sampler.FrameMs.OrderBy(x => x).ToList();
            if (sorted.Count > 0)
                lines.Insert(1, $"#perf frame ms: median {sorted[sorted.Count / 2]:0.0}, 95% {sorted[(int)(sorted.Count * 0.95)]:0.0}, 99% {sorted[(int)(sorted.Count * 0.99)]:0.0}, worst {sorted[sorted.Count - 1]:0.0}; " +
                                $"{sampler.GcCount} garbage collections, {sampler.AllocatedMb / Math.Max(1, frames) * 1024:0.0} KB managed heap growth a frame");
            int at = 2;
            foreach (Marker m in recorders.Where(m => m.Frames > 0))
            {
                bool time = m.Recorder.UnitType == Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds;
                double v = m.Sum / m.Frames;
                lines.Insert(at++, $"#perf unity {m.Name,-36} {(time ? $"{v / 1e6:0.000} ms" : m.Recorder.UnitType == Unity.Profiling.ProfilerMarkerDataUnit.Bytes ? $"{v / 1024:0.0} KB" : $"{v:0}")} a frame");
            }
            if (recorders.All(m => m.Frames == 0)) lines.Insert(at, "#perf unity: no Unity profiler markers in this (release) build");
            double total = stats.Values.Sum(s => (double)s.Ticks) * toMs / frames;
            lines.AddRange(hitches);
            lines.Add($"#perf sum of all timed methods (inclusive, overlaps counted twice): {total:0.00} ms a frame");
            return string.Join("\n", lines);
        }

        /// <summary>Milliseconds a frame spent in the methods named (Type.Method), summed (0 if none ran).</summary>
        public static double MsPerFrame(params string[] names)
        {
            if (sampler == null || sampler.Frames == 0) return 0;
            double toMs = 1000.0 / Stopwatch.Frequency;
            return stats.Values.Where(x => names.Contains(x.Name)).Sum(x => (double)x.Ticks) * toMs / sampler.Frames;
        }

        /// <summary>Real milliseconds a frame so far.</summary>
        public static double FrameMs => sampler == null || sampler.Frames == 0 ? 0 : 1000.0 * sampler.Seconds / sampler.Frames;

                /// <summary>Counts frames, real time, physics steps and the scene's towers and monsters.</summary>
        internal sealed class Sampler : MonoBehaviour
        {
            public int Frames, FixedSteps, MaxEnemies;
            public long Towers, Enemies;
            public double Seconds;

            public readonly List<float> FrameMs = new List<float>();
            public int GcCount;
            public double AllocatedMb;
            private int gcStart = -1;
            private long lastHeap;

            public void Clear() { Frames = FixedSteps = MaxEnemies = 0; Towers = Enemies = 0; Seconds = 0; FrameMs.Clear(); gcStart = -1; AllocatedMb = 0; }

            private void FixedUpdate() => FixedSteps++;

            private void Update()
            {
                Frames++;
                Seconds += Time.unscaledDeltaTime;
                FrameMs.Add(Time.unscaledDeltaTime * 1000f);
                EndFrame(Time.unscaledDeltaTime * 1000f, Frames);
                if (gcStart < 0) { gcStart = GC.CollectionCount(0); lastHeap = GC.GetTotalMemory(false); }
                GcCount = GC.CollectionCount(0) - gcStart;
                long heap = GC.GetTotalMemory(false);
                if (heap > lastHeap) AllocatedMb += (heap - lastHeap) / 1048576.0;
                lastHeap = heap;
                SampleRecorders();
                int enemies = SpawnManager.instance != null ? SpawnManager.instance.currentEnemies.Count : 0;
                Enemies += enemies;
                MaxEnemies = Math.Max(MaxEnemies, enemies);
                if (TowerManager.instance != null && Frames % 30 == 1) lastTowers = FindObjectsOfType<Tower>().Length;
                Towers += lastTowers;
            }

            private int lastTowers;
        }
    }
}
