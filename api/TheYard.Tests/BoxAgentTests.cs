using System.Diagnostics;
using System.Text.Json;

namespace TheYard.Tests;

/// <summary>
/// The box agent's GPU read (ADR: The box reports itself, the addendum on the GPUs), run as the box runs it: Python and
/// the agent's own module, with an nvidia-smi on the path that answers from a script in a throwaway folder, so no
/// card and no post is touched. The agent before version 3 read the cards once, at its start, and never again when
/// nvidia-smi answered in under 100 ms; these hold the parse of a busy minute and a reading that moves with the cards.
/// </summary>
public sealed class BoxAgentTests
{
    /// <summary>
    /// nvidia-smi's answer to agent 3's twelve-field query with both cards busy: the figures guard.log polled at 12:56:54
    /// CST on 10 December 2026 (load, temperature, draw), the cards' own UUIDs, caps and the highest cap each accepts, in
    /// the order and format of --format=csv,noheader,nounits, with no factory limit after the name.
    /// </summary>
    private const string Busy =
        "GPU-c4c738be-b518-0d74-66d4-73ac84e906e9, 0, 100, 41, 6121, 8192, 60, 161.60, 160.00, 215.00, P2, NVIDIA GeForce RTX 2080\n"
        + "GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91, 1, 89, 0, 3027, 8192, 57, 226.10, 220.00, 245.00, P2, NVIDIA GeForce RTX 2080\n";

    /// <summary>
    /// The box's own line with both cards busy, as nvidia-smi printed it on 10 December 2026 (nvidia-smi-busy.csv), with
    /// each card's factory limit, power.default_limit, after the name as the thirteenth field.
    /// </summary>
    private const string BusyWithDefault =
        "GPU-c4c738be-b518-0d74-66d4-73ac84e906e9, 0, 68, 29, 1443, 8192, 59, 158.95, 155.00, 240.00, P2, NVIDIA GeForce RTX 2080, 215.00\n"
        + "GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91, 1, 77, 0, 893, 8192, 55, 196.60, 230.00, 300.00, P0, NVIDIA GeForce RTX 2080, 245.00\n";

    [Fact]
    public void The_agent_reads_the_factory_limit_from_the_end_of_the_line_and_keeps_the_name_whole()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        using var parsed = Parse(BusyWithDefault);
        var steady = parsed.RootElement[0];
        var hot = parsed.RootElement[1];

        Assert.Equal("GPU-c4c738be-b518-0d74-66d4-73ac84e906e9", steady.GetProperty("uuid").GetString());
        Assert.Equal(155, steady.GetProperty("power_limit_w").GetDouble());
        Assert.Equal(240, steady.GetProperty("power_max_limit_w").GetDouble());
        Assert.Equal(215, steady.GetProperty("power_default_limit_w").GetDouble());
        Assert.Equal("NVIDIA GeForce RTX 2080", steady.GetProperty("name").GetString());
        Assert.Equal("GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91", hot.GetProperty("uuid").GetString());
        Assert.Equal(196.6, hot.GetProperty("power_w").GetDouble());
        Assert.Equal(230, hot.GetProperty("power_limit_w").GetDouble());
        Assert.Equal(300, hot.GetProperty("power_max_limit_w").GetDouble());
        Assert.Equal(245, hot.GetProperty("power_default_limit_w").GetDouble());
        Assert.Equal("NVIDIA GeForce RTX 2080", hot.GetProperty("name").GetString());
    }

    [Fact]
    public void A_name_with_a_comma_keeps_every_word_and_a_factory_limit_not_read_stays_out_of_it()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        using var parsed = Parse(
            "GPU-c4c738be-b518-0d74-66d4-73ac84e906e9, 0, 68, 29, 1443, 8192, 59, 158.95, 155.00, 240.00, P2, NVIDIA A, B, 215.00\n"
            + "GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91, 1, 77, 0, 893, 8192, 55, 196.60, 230.00, 300.00, P0, NVIDIA A, B\n"
            + "GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91, 2, 77, 0, 893, 8192, 55, 196.60, 230.00, 300.00, P0, NVIDIA GeForce RTX 2080, [N/A]\n");

        Assert.Equal("NVIDIA A, B", parsed.RootElement[0].GetProperty("name").GetString());
        Assert.Equal(215, parsed.RootElement[0].GetProperty("power_default_limit_w").GetDouble());
        Assert.Equal("NVIDIA A, B", parsed.RootElement[1].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, parsed.RootElement[1].GetProperty("power_default_limit_w").ValueKind);
        Assert.Equal("NVIDIA GeForce RTX 2080", parsed.RootElement[2].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, parsed.RootElement[2].GetProperty("power_default_limit_w").ValueKind);
    }

    [Fact]
    public void The_agent_parses_a_busy_minute_by_uuid_with_the_enforced_cap_and_the_highest_cap()
    {
        // The agent runs on the box's Linux, and the gate's runners are Linux; a Windows checkout may have no python3.
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        string code = $"import json, theyard_box_agent as a; print(json.dumps(a.parse_gpus({JsonSerializer.Serialize(Busy)}, [], 'at')))";
        using var parsed = JsonDocument.Parse(Python(code, null));
        var hot = parsed.RootElement[1];

        Assert.Equal("GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91", hot.GetProperty("uuid").GetString());
        Assert.Equal(1, hot.GetProperty("index").GetInt32());
        Assert.Equal("NVIDIA GeForce RTX 2080", hot.GetProperty("name").GetString());
        Assert.Equal(89, hot.GetProperty("load").GetDouble());
        Assert.Equal(0, hot.GetProperty("encoder_load").GetDouble());
        Assert.Equal(57, hot.GetProperty("temp").GetDouble());
        Assert.Equal(226.1, hot.GetProperty("power_w").GetDouble());
        Assert.Equal(220, hot.GetProperty("power_limit_w").GetDouble());
        Assert.Equal(245, hot.GetProperty("power_max_limit_w").GetDouble());
        Assert.Equal(JsonValueKind.Null, hot.GetProperty("power_default_limit_w").ValueKind);
        Assert.Equal(3027L * 1048576, hot.GetProperty("mem_used_b").GetInt64());
        Assert.Equal("at", hot.GetProperty("read_at").GetString());
        Assert.Equal(41, parsed.RootElement[0].GetProperty("encoder_load").GetDouble());
        Assert.Equal(160, parsed.RootElement[0].GetProperty("power_limit_w").GetDouble());
    }

    [Fact]
    public void The_agent_reads_the_cards_again_every_five_ticks_when_nvidia_smi_answers_fast()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        string bin = Path.Combine(Path.GetTempPath(), $"box-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(bin);
        try
        {
            // An nvidia-smi that answers at once, its hot card's load one higher at every query.
            string smi = Path.Combine(bin, "nvidia-smi");
            File.WriteAllText(smi, $$"""
                #!/bin/sh
                n=$(cat "{{bin}}/count" 2>/dev/null || echo 0); n=$((n+1)); echo $n > "{{bin}}/count"
                case "$*" in *--query-gpu=uuid*) echo "GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91, 0, $n, 0, 3027, 8192, 57, 226.10, 220.00, 245.00, P2, NVIDIA GeForce RTX 2080";; esac
                """.Replace("\r", "", StringComparison.Ordinal));
            File.SetUnixFileMode(smi, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            string code = "import json, theyard_box_agent as a\nr = a.Reader()\nprint(json.dumps([r.sample()[0]['gpus'][0] for _ in range(11)]))";
            using var ticks = JsonDocument.Parse(Python(code, bin));
            var loads = ticks.RootElement.EnumerateArray().Select(gpu => gpu.GetProperty("load").GetDouble()).ToList();

            Assert.Equal(3, loads.Distinct().Count());
            Assert.Equal(loads[0], loads[4]);
            Assert.True(loads[5] > loads[4], $"the sixth tick reads the cards again: {string.Join(", ", loads)}");
            Assert.True(loads[10] > loads[9], $"and the eleventh: {string.Join(", ", loads)}");
            Assert.All(ticks.RootElement.EnumerateArray(), gpu => Assert.False(string.IsNullOrEmpty(gpu.GetProperty("read_at").GetString())));
            Assert.Equal("GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91", ticks.RootElement[0].GetProperty("uuid").GetString());
        }
        finally
        {
            Directory.Delete(bin, recursive: true);
        }
    }

    /// <summary>What the agent's parse makes of <paramref name="csv"/>, nvidia-smi's answer, as JSON.</summary>
    private static JsonDocument Parse(string csv) =>
        JsonDocument.Parse(Python($"import json, theyard_box_agent as a; print(json.dumps(a.parse_gpus({JsonSerializer.Serialize(csv)}, [], 'at')))", null));

    /// <summary>Runs Python code beside the agent with <paramref name="bin"/> first on the path, and gives back what it printed.</summary>
    private static string Python(string code, string? bin)
    {
        var start = new ProcessStartInfo("python3", ["-c", code])
        {
            WorkingDirectory = Path.Combine(Repo.Root(), "scripts", "box-agent"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (bin is not null)
        {
            start.Environment["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        }
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "the agent did not answer in a minute");
        Assert.True(process.ExitCode == 0, errors.GetAwaiter().GetResult());
        return output.GetAwaiter().GetResult();
    }
}
