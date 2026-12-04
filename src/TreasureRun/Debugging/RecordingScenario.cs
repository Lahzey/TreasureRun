using System.Collections;
using System.IO;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.Recording;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Run recording (docs/run-recording.md): switched on mid-run it joins at the next wave; the file gets the run's
    /// settings, a board snapshot (towers, routes), the wave's outcome and a treasure pick with its offer; switched off
    /// it closes the run. Restores the setting.
    /// </summary>
    internal sealed class RecordingScenario : Scenario
    {
        public override string Name => "recording";
        public override string Description => "Run recording: joins mid-run, snapshots the board, records waves and picks, closes when switched off.";

        public override IEnumerator Run(ScenarioContext c)
        {
            bool was = ModConfig.RecordingEnabled.Value;
            if (was) ModConfig.RecordingEnabled.Value = false; // start from a closed recording
            yield return PoiScenarios.OpenButtons(c);
            if (!DevConsole.GodMode) DevConsole.Execute("god");
            Vector3? at = c.TrackPoint(6f);
            if (at != null) c.BuildNear("CrossbowTower", at.Value, 1f, 3f);

            ModConfig.RecordingEnabled.Value = true;
            c.Expect(RunRecorder.Recording, "switching it on mid-run opens a recording");
            string path = RunRecorder.Location;
            for (int i = 0; i < 2; i++)
            {
                DevConsole.Execute("wave");
                yield return c.Wait(0.5f);
                yield return PoiScenarios.OpenButtons(c);
            }
            if (TreasureRunMode.Active)
            {
                DevConsole.Execute("offer 3");
                yield return c.Wait(0.5f);
                DevConsole.Execute("pick 0");
                yield return c.Wait(0.5f);
            }
            ModConfig.RecordingEnabled.Value = false;
            c.Expect(!RunRecorder.Recording, "switching it off closes the recording");
            if (was) ModConfig.RecordingEnabled.Value = true;

            c.Expect(path != null && File.Exists(path), $"the file exists ({Path.GetFileName(path ?? "")})");
            if (path == null || !File.Exists(path)) yield break;
            string[] lines = File.ReadAllLines(path);
            string first = lines.FirstOrDefault() ?? "", last = lines.LastOrDefault() ?? "";
            c.Expect(first.Contains("\"event\":\"run_start\"") && first.Contains("\"how\":\"joined\""), "it starts with run_start (joined)");
            c.Expect(lines.Count(l => l.Contains("\"event\":\"wave_start\"")) >= 2, "a board snapshot at each wave start");
            string snap = lines.FirstOrDefault(l => l.Contains("\"event\":\"wave_start\"")) ?? "";
            c.Expect(snap.Contains("\"type\":\"Crossbow\"") && snap.Contains("\"routes\":[{\"xz\":["), "the snapshot has the towers and the routes");
            c.Expect(lines.Count(l => l.Contains("\"event\":\"wave_end\"")) >= 2, "each wave's outcome");
            if (TreasureRunMode.Active)
                c.Expect(lines.Any(l => l.Contains("\"event\":\"pick\"") && l.Contains("\"kind\":\"treasure_offer\"") && l.Contains("\"choice\":\"treasure:")),
                    "the treasure pick with its offer");
            c.Expect(last.Contains("\"event\":\"run_end\"") && last.Contains("\"result\":\"stopped\""), "it ends with run_end (stopped)");
            c.Expect(lines.All(l => l.StartsWith("{\"run\":\"") && l.Contains(",\"seq\":") && l.EndsWith("}")),
                $"one JSON object per line, each with its run id and sequence number ({lines.Length} lines)");
            // A sample for the database importer (tools/runs/import_runs.py), then the recording goes.
            File.Copy(path, Path.Combine(Path.GetDirectoryName(path) ?? ".", "..", "console", "recording-sample.jsonl"), true);
            File.Delete(path);
        }
    }
}
