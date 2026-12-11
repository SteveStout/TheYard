using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The box's GPUs as the card and the live panel show them (ADR: The box reports itself, the addendum on the GPUs): each
/// card named by its UUID and its role, never by an index that moves; the cap the driver enforces with the card's factory
/// limit and the highest cap the driver accepts beside it; when the cards were read, in seconds while fresh and stale past
/// two minutes or when the agent never said; and the box's own lines, amber at 75 °C or 85 % of the memory, red at 80 °C
/// or 95 %.
/// </summary>
public sealed class BoxGpuTests
{
    /// <summary>12:57:06 CST on Thursday 10 December 2026, twelve seconds after the busy minute below was read.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 57, 6, TimeSpan.Zero);

    /// <summary>When the busy reading was taken: guard.log's poll of 12:56:54 CST.</summary>
    private static readonly DateTimeOffset Read = new(2026, 12, 10, 18, 56, 54, TimeSpan.Zero);

    /// <summary>
    /// Both cards busy, as the version 4 agent parses nvidia-smi's CSV (BoxAgentTests holds the parse): the hot card at index
    /// 1, 89 %, 57 °C, 226.1 W against its 220 W cap, factory limit 245 W, highest cap 300 W; the steady card at index 0,
    /// 100 %, 60 °C, 161.6 W against 160 W, factory limit 215 W, highest cap 240 W. The load, temperature and draw are
    /// guard.log's at that poll.
    /// </summary>
    private static BoxSnapshot Busy() => BoxSamples.Snapshot(Read) with
    {
        Gpus =
        [
            new(0, "NVIDIA GeForce RTX 2080", 100, 6121L * 1048576, 8192L * 1048576, 60, null, null, 161.6, 160, "P2", BoxGpuRules.Steady.Uuid, 41, 240, Read, 215),
            new(1, "NVIDIA GeForce RTX 2080", 89, 3027L * 1048576, 8192L * 1048576, 57, null, null, 226.1, 220, "P2", BoxGpuRules.Hot.Uuid, 0, 300, Read, 245),
        ],
    };

    /// <summary>
    /// What the card held at 11:09 on 10 December while both cards were busy: a snapshot posted seconds ago by agent 2, its
    /// GPU figures the ones it read once at its start after the 8 December boot, with no UUID and no time on them.
    /// </summary>
    private static BoxSnapshot Today() => BoxSamples.Snapshot(Now.AddSeconds(-25)) with
    {
        AgentVersion = "2",
        Gpus =
        [
            new(0, "NVIDIA GeForce RTX 2080", 0, 9L * 1048576, 8192L * 1048576, 41, null, null, 53, 215, "P0"),
            new(1, "NVIDIA GeForce RTX 2080", 1, 1L * 1048576, 8192L * 1048576, 37, null, null, 52, 245, "P0"),
        ],
    };

    private static string[] Cells(CloudRow row, int index) => [.. row.Table!.Rows[index].Select(cell => cell.Text)];

    [Fact]
    public void Each_card_is_named_by_its_uuid_and_role_whatever_its_index()
    {
        Assert.Equal("hot (bottom)", BoxGpuRules.Label("GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91", 0));
        Assert.Equal("hot (bottom)", BoxGpuRules.Label("GPU-462A8A8C-9F77-DC4C-DE2B-E4F6F5B25B91", 1));
        Assert.Equal("steady (top)", BoxGpuRules.Label("GPU-c4c738be-b518-0d74-66d4-73ac84e906e9", 1));
        Assert.Equal("GPU 2", BoxGpuRules.Label("GPU-00000000-0000-0000-0000-000000000000", 2));
        Assert.Equal("GPU 0", BoxGpuRules.Label(null, 0));
        Assert.Equal("hot", BoxGpuRules.Key(BoxGpuRules.Hot.Uuid, 1));
        Assert.Equal("gpu3", BoxGpuRules.Key(null, 3));

        var row = BoxRows.Gpus(Busy(), Now);
        Assert.Equal("hot (bottom) · GPU 1", Cells(row, 0)[0]);
        Assert.Equal("steady (top) · GPU 0", Cells(row, 1)[0]);
    }

    [Fact]
    public void A_busy_minute_reads_as_busy_with_the_enforced_cap_first_and_the_factory_limit_and_highest_cap_beside_it()
    {
        var row = BoxRows.Gpus(Busy(), Now);

        Assert.Equal(["Card", "Load", "Encoder", "Memory", "Temp", "Power", "State"], row.Table!.Columns);
        Assert.Equal(["hot (bottom) · GPU 1", "89 %", "0 %", "3.0 GiB of 8.0 GiB", "57 °C", "226 W of 220 W cap · factory 245 W · max 300 W", "P2"], Cells(row, 0));
        Assert.Equal(["steady (top) · GPU 0", "100 %", "41 %", "6.0 GiB of 8.0 GiB", "60 °C", "162 W of 160 W cap · factory 215 W · max 240 W", "P2"], Cells(row, 1));
        Assert.Equal("as of 12:56:54, 12 s ago", row.Answer);
        Assert.Equal("good", row.Tone);
        Assert.Equal(89, BoxSource.Values(Busy())["gpu_hot"]);
        Assert.Equal(100, BoxSource.Values(Busy())["gpu_steady"]);
    }

    [Fact]
    public void Agent_3_sends_no_factory_limit_so_the_highest_cap_reads_max_and_never_factory()
    {
        var agent3 = Busy() with { Gpus = [.. Busy().Gpus.Select(gpu => gpu with { PowerDefaultLimitW = null })] };
        var row = BoxRows.Gpus(agent3, Now);

        Assert.Equal("226 W of 220 W cap · max 300 W", Cells(row, 0)[5]);
        Assert.Equal("162 W of 160 W cap · max 240 W", Cells(row, 1)[5]);
    }

    [Fact]
    public void Each_power_figure_shows_only_when_the_agent_sent_it()
    {
        var hot = Busy().Gpus[1];

        Assert.Equal("53 W of 215 W cap", BoxGpuRow.Power(Today().Gpus[0]));
        Assert.Equal("226 W of 220 W cap · factory 245 W", BoxGpuRow.Power(hot with { PowerMaxLimitW = null }));
        Assert.Equal("not read", BoxGpuRow.Power(hot with { PowerW = null }));
    }

    [Fact]
    public void The_rule_line_names_the_cap_the_factory_limit_and_the_highest_cap()
    {
        var row = BoxRows.Gpus(Busy(), Now);

        Assert.EndsWith(
            "power is the draw against the cap the driver enforces, the factory limit and the highest cap the driver accepts beside it",
            row.Detail[0].Text,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(119, "as of 12:56:54, 119 s ago", "good")]
    [InlineData(120, "as of 12:56:54, 120 s ago", "good")]
    [InlineData(122, "stale, as of 12:56:54, 2 min ago", "warning")]
    public void A_fresh_reading_says_its_age_in_seconds_and_a_stale_one_in_minutes(int seconds, string answer, string tone)
    {
        var row = BoxRows.Gpus(Busy(), Read.AddSeconds(seconds));

        Assert.Equal(answer, row.Answer);
        Assert.Equal(tone, row.Tone);
    }

    [Fact]
    public void Todays_snapshot_from_agent_2_reads_stale_and_never_fine()
    {
        var row = BoxRows.Gpus(Today(), Now);

        Assert.Equal("warning", row.Tone);
        Assert.StartsWith("stale:", row.Answer, StringComparison.Ordinal);
        Assert.Contains("install the new agent", row.Answer, StringComparison.Ordinal);
        Assert.Equal("GPU 0 · GPU 0", Cells(row, 0)[0]);
        Assert.Null(BoxSource.Values(Today())["gpu_hot"]);
        Assert.Null(BoxSource.Values(Today())["gpu_steady"]);
    }

    [Fact]
    public void A_reading_over_two_minutes_old_is_amber_and_says_stale()
    {
        Assert.False(BoxGpuRules.IsStale(Read, Read.AddSeconds(120)));
        Assert.True(BoxGpuRules.IsStale(Read, Read.AddSeconds(121)));
        Assert.True(BoxGpuRules.IsStale(null, Read));

        var row = BoxRows.Gpus(Busy(), Read.AddMinutes(3));
        Assert.Equal("warning", row.Tone);
        Assert.Equal("stale, as of 12:56:54, 3 min ago", row.Answer);
        Assert.Null(BoxSource.Values(Busy() with { At = Read.AddMinutes(3) })["gpu_hot"]);
    }

    [Theory]
    [InlineData(74.9, 50, BoxGpuLevel.Fine)]
    [InlineData(75, 50, BoxGpuLevel.Amber)]
    [InlineData(79.9, 50, BoxGpuLevel.Amber)]
    [InlineData(80, 50, BoxGpuLevel.Red)]
    [InlineData(60, 84.9, BoxGpuLevel.Fine)]
    [InlineData(60, 85, BoxGpuLevel.Amber)]
    [InlineData(60, 95, BoxGpuLevel.Red)]
    public void The_lines_are_75_and_80_degrees_and_85_and_95_per_cent_of_memory(double celsius, double memoryShare, BoxGpuLevel level)
    {
        var gpu = Busy().Gpus[1] with { Temp = celsius, MemUsedB = (long)(memoryShare * 100), MemTotalB = 10_000 };
        Assert.Equal(level, BoxGpuRules.Level(gpu, Now));
    }

    [Fact]
    public void A_stale_card_is_amber_unless_its_last_reading_was_red()
    {
        var hot = Busy().Gpus[1];
        Assert.Equal(BoxGpuLevel.Amber, BoxGpuRules.Level(hot, Now.AddMinutes(5)));
        Assert.Equal(BoxGpuLevel.Red, BoxGpuRules.Level(hot with { Temp = 81 }, Now.AddMinutes(5)));
        Assert.Equal("alarm", BoxRows.Gpus(Busy() with { Gpus = [hot with { Temp = 81 }] }, Now).Tone);
    }

    [Fact]
    public void The_live_read_names_each_card_by_its_role_hot_first_with_when_it_was_read()
    {
        var sample = BoxSamples.Sample(Read);
        var cards = ReadBoxLiveHandler.Cards([sample], Now);

        Assert.Equal(["hot", "steady"], cards.Select(card => card.Key));
        Assert.Equal(["hot (bottom)", "steady (top)"], cards.Select(card => card.Label));
        Assert.Equal([1, 0], cards.Select(card => card.Index));
        Assert.All(cards, card => Assert.Equal(Read.ToUnixTimeMilliseconds(), card.ReadAtMs));
        Assert.All(cards, card => Assert.Equal(12, card.AgeSeconds));
        Assert.All(cards, card => Assert.False(card.Stale));

        var old = ReadBoxLiveHandler.Cards([sample with { Gpus = [new(0, 0), new(1, 1)] }], Now);
        Assert.Equal(["gpu0", "gpu1"], old.Select(card => card.Key));
        Assert.All(old, card => Assert.True(card.Stale));
        Assert.Empty(ReadBoxLiveHandler.Cards([], Now));
    }

    [Fact]
    public void An_encoder_load_past_100_is_refused_like_any_other_load()
    {
        var busy = Busy();
        Assert.Null(BoxSnapshotRules.Validate(busy, Now));
        Assert.Equal("every load is 0 to 100.", BoxSnapshotRules.Validate(busy with { Gpus = [busy.Gpus[0] with { EncoderLoad = 101 }] }, Now));
        Assert.Equal("every load is 0 to 100.", BoxSnapshotRules.Validate(BoxSamples.Sample(Now) with { Gpus = [new(0, 50, null, -1)] }, Now));
    }
}
