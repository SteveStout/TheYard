using System.Diagnostics;
using System.Text.Json;

namespace TheYard.Tests;

/// <summary>
/// The box agent's factory reading (ADR: A lane is private until it is marked public), run as the box runs it: Python
/// and the agent's own module over a throwaway dispatch folder, with no gate read and no post. A lane with no Public
/// line and a made-up company in every other field puts none of it in the output; a public lane sends the allow list
/// and nothing else of its folder. Every name here is made up.
/// </summary>
public sealed class FactoryAgentTests
{
    private const string Company = "Example Co";

    private static void Lane(string dispatch, string folder, string name, object header, string progress, string started = "2026-12-29T19:06:44+00:00")
    {
        string path = Path.Combine(dispatch, folder, name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "meta.json"), JsonSerializer.Serialize(new { lane = name, item = $"22-{name}.md", header, attempt = 1, started, last_event = "2026-12-29T20:00:00+00:00", stage = "running", slot = "deep", session_id = Company }));
        File.WriteAllText(Path.Combine(path, "PROGRESS.md"), progress);
        File.WriteAllText(Path.Combine(path, "prompt.md"), $"Apply to {Company} for the role {Company} posted.");
    }

    [Fact]
    public void A_private_lane_sends_only_its_count_and_a_public_lane_only_its_allow_list()
    {
        // The agent runs on the box's Linux, and the gate's runners are Linux; a Windows checkout may have no python3.
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        string dispatch = Path.Combine(Path.GetTempPath(), "factory-agent-" + Guid.NewGuid().ToString("N"));
        try
        {
            Lane(dispatch, "running", "example1230", new { lane = "example1230", model = Company, scope = Company, approved_by = Company, entered_by = Company, done_note = Company, holds = Company },
                $"PROGRESS | 40% | step 3 of 8: write to {Company} | about 10 min left | 17:40 CST\nFound: {Company}\n");
            Lane(dispatch, "running", "example1231", new { lane = "example1231", model = "claude-opus-5-5", @public = "Search indexing", public_area = "searching", approved_by = Company, scope = "theyard" },
                $"PROGRESS | 12% | step 2 of 6: build {Company}'s page | about 60 min left | 13:30 CST\nFound: {Company}\n");
            Lane(dispatch, Path.Combine("done", "2026-12-29"), "example1232", new { lane = "example1232", model = "claude-sonnet-5-5", @public = "Docs load fast", public_area = "Docs", public_note = "The docs answer fast.", approved_by = Company },
                $"PROGRESS | 100% | step 8 of 8: {Company} | 17:40 CST\n", "2026-12-29T10:00:00+00:00");
            Lane(dispatch, Path.Combine("done", "2026-12-29"), "example1233", new { lane = "example1233", model = Company }, Company);

            string output = Python(
                "import json, theyard_box_agent as a\n"
                + $"print(json.dumps(a.Factory('k' * 32, dispatch={JsonSerializer.Serialize(dispatch)}).reading()))");
            Assert.DoesNotContain("Example", output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("example12", output, StringComparison.Ordinal);
            using var reading = JsonDocument.Parse(output.Split('\n').Last(line => line.StartsWith('{')));
            Assert.Equal(1, reading.RootElement.GetProperty("private_running").GetInt32());
            var lanes = reading.RootElement.GetProperty("lanes").EnumerateArray().ToList();
            Assert.Equal(2, lanes.Count);
            string[] allowed = ["key", "title", "area", "note", "model", "state", "queued_at", "started_at", "finished_at", "step", "steps", "attempt", "version", "commit", "gate_runs"];
            Assert.All(lanes, lane => Assert.Equal(allowed, lane.EnumerateObject().Select(field => field.Name)));
            var running = lanes.Single(lane => lane.GetProperty("title").GetString() == "Search indexing");
            Assert.Matches("^[0-9a-f]{12}$", running.GetProperty("key").GetString()!);
            Assert.Equal(("Other", "Claude Opus 5.5", "building", 2, 6), (running.GetProperty("area").GetString(), running.GetProperty("model").GetString(), running.GetProperty("state").GetString(), running.GetProperty("step").GetInt32(), running.GetProperty("steps").GetInt32()));
            var finished = lanes.Single(lane => lane.GetProperty("title").GetString() == "Docs load fast");
            Assert.Equal(("Docs", "The docs answer fast.", "ended", "Claude Sonnet 5.5"), (finished.GetProperty("area").GetString(), finished.GetProperty("note").GetString(), finished.GetProperty("state").GetString(), finished.GetProperty("model").GetString()));
            Assert.Equal(JsonValueKind.Null, finished.GetProperty("step").ValueKind);
        }
        finally
        {
            Directory.Delete(dispatch, recursive: true);
        }
    }

    [Fact]
    public void The_run_key_names_no_lane_and_the_model_reads_in_words()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        string output = Python("import json, theyard_box_agent as a\nprint(json.dumps([a.run_key('k', 'example1230', 's'), a.run_key('k', 'example1230', 't'), a.model_words('claude-opus-5-5'), a.model_words('Example Co'), a.area_of('tests'), a.plan_step('PROGRESS | 5% | step 1 of 8: open | 16:26 CST')]))");
        using var parsed = JsonDocument.Parse(output);
        var row = parsed.RootElement;
        Assert.NotEqual(row[0].GetString(), row[1].GetString());
        Assert.Matches("^[0-9a-f]{12}$", row[0].GetString()!);
        Assert.Equal("Claude Opus 5.5", row[2].GetString());
        Assert.Equal(JsonValueKind.Null, row[3].ValueKind);
        Assert.Equal("Tests", row[4].GetString());
        Assert.Equal([1, 8], row[5].EnumerateArray().Select(n => n.GetInt32()));
    }

    /// <summary>Runs Python code beside the agent and gives back what it printed.</summary>
    private static string Python(string code)
    {
        var start = new ProcessStartInfo("python3", ["-c", code])
        {
            WorkingDirectory = Path.Combine(Repo.Root(), "scripts", "box-agent"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "the agent did not answer in a minute");
        Assert.True(process.ExitCode == 0, errors.GetAwaiter().GetResult());
        return output.GetAwaiter().GetResult();
    }
}
