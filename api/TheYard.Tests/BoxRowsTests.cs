using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The box's rows' tables (ADR: The box reports itself): each core with its clock and temperature, the memory pools,
/// the interfaces by name with the loopback left out, each file system with the array's state, each sensor with its
/// own marks, and each service with how long it has been up; and the reporting row's edges, the newest snapshot held
/// or kept, whichever is later, and the hour the recorder keeps.
/// </summary>
public sealed class BoxRowsTests
{
    private static readonly DateTimeOffset Nine = BoxSamples.Nine;

    private static IReadOnlyList<string> Cells(CloudRow row, int index) => [.. row.Table.Rows[index].Select(cell => cell.Text)];

    [Fact]
    public void The_cores_table_names_each_core_with_its_load_clock_and_temperature()
    {
        var row = BoxRows.Cores(BoxSamples.Snapshot());

        Assert.Equal(["Core", "Load", "Clock", "Temp"], row.Table.Columns);
        Assert.Equal(4, row.Table.Rows.Count);
        Assert.Equal(["CPU1", "26.8 %", "4.00 GHz", "41 °C"], Cells(row, 0));
        Assert.Equal(["CPU3", "28.1 %", "3.98 GHz", "40 °C"], Cells(row, 2));
        Assert.StartsWith("all 4 at 27 to 31 %", row.Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_memory_table_holds_the_three_pools_and_the_answer_reads_used_of_total()
    {
        var row = BoxRows.Memory(BoxSamples.Snapshot());

        Assert.Equal("7.9 GiB of 31.3 GiB", row.Answer);
        Assert.Equal(["Memory", "Cache", "Swap"], row.Table.Rows.Select(cells => cells[0].Text));
        Assert.Equal(["Swap", "0 B", "2.0 GiB", "0 %"], Cells(row, 2));
        Assert.Equal("alarm", BoxRows.Memory(BoxSamples.Snapshot() with { Memory = new(100, 96, 1, 3) }).Tone);
        Assert.Equal("warning", BoxRows.Memory(BoxSamples.Snapshot() with { Memory = new(100, 86, 1, 13) }).Tone);
    }

    [Fact]
    public void A_few_kilobytes_of_swap_at_low_memory_is_green_and_swap_past_its_line_is_amber()
    {
        long gib = 1024L * 1024 * 1024;
        var calm = BoxSamples.Snapshot() with { Memory = new(32 * gib, 6 * gib, 24 * gib, gib), Swap = new(2 * gib, 8 * 1024) };
        var busy = calm with { Swap = new(2 * gib, 300L * 1024 * 1024) };
        var small = calm with { Swap = new(gib, 120L * 1024 * 1024) };

        Assert.Equal("good", BoxRows.Memory(calm).Tone);
        Assert.Equal("warning", BoxRows.Memory(busy).Tone);
        Assert.Equal("warning", BoxRows.Memory(small).Tone);
        Assert.Contains("swap amber past 10 % of it or 256.0 MiB, whichever is smaller", BoxRows.Memory(calm).Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Parked_swap_with_nothing_paging_is_green_and_paging_pressure_or_a_swap_the_memory_cannot_take_back_is_amber()
    {
        // WickedAwsome on 19 November (ADR-127, the addendum on paging): 1.9 of 2.0 GiB in swap, 0 B/s in and out, no
        // pressure and 22 GiB available. The occupancy line read amber; the box was fine. Parked pages are not pressure.
        long gib = 1024L * 1024 * 1024;
        var parked = BoxSamples.Snapshot() with { Memory = new(32 * gib, 8 * gib, 20 * gib, 3 * gib, 22 * gib, 0), Swap = new(2 * gib, 1_900L * 1024 * 1024, 0, 0) };
        var paging = parked with { Swap = parked.Swap with { InBps = 700L * 1024, OutBps = 400L * 1024 } };
        var pressed = parked with { Memory = parked.Memory with { PressurePercent = 12 } };
        var cornered = parked with { Memory = parked.Memory with { AvailableB = gib } };
        var halfFullCornered = cornered with { Swap = cornered.Swap with { UsedB = gib } };

        Assert.Equal("good", BoxRows.Memory(parked).Tone);
        Assert.Equal("warning", BoxRows.Memory(paging).Tone);
        Assert.Equal("warning", BoxRows.Memory(pressed).Tone);
        Assert.Equal("warning", BoxRows.Memory(cornered).Tone);
        Assert.Equal("good", BoxRows.Memory(halfFullCornered).Tone);
        Assert.Contains("moving 0 B/s in and 0 B/s out over five minutes, memory pressure 0 %", BoxRows.Memory(parked).Detail[0].Text, StringComparison.Ordinal);
        Assert.Contains("swap amber when 1.0 MiB/s moves through it", BoxRows.Memory(parked).Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_snapshot_from_an_agent_that_reads_no_paging_keeps_the_occupancy_line_and_says_why()
    {
        long gib = 1024L * 1024 * 1024;
        var older = BoxSamples.Snapshot() with { Memory = new(32 * gib, 8 * gib, 20 * gib, 3 * gib), Swap = new(2 * gib, 1_900L * 1024 * 1024) };

        Assert.Equal("warning", BoxRows.Memory(older).Tone);
        Assert.Contains("(the agent reads no paging yet)", BoxRows.Memory(older).Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stopped_must_run_unit_stays_red_and_names_the_command_that_restarts_it()
    {
        var snapshot = BoxSamples.Snapshot();
        var stopped = snapshot with { Services = [.. snapshot.Services.Select(service => service.Unit == "claude-remote-control.service" ? service with { ActiveState = "inactive", SubState = "dead" } : service)] };
        var row = BoxRows.Services(stopped, Nine);

        Assert.Equal("alarm", row.Tone);
        Assert.Equal("not running: claude-remote-control.service, restart with systemctl --user restart claude-remote-control.service", row.Detail[0].Text);
        Assert.Equal("sudo systemctl restart ssh.service", BoxRows.RestartCommand("ssh.service", "system"));
    }

    [Fact]
    public void The_morning_run_waiting_for_its_timer_counts_as_up_and_a_failed_one_reads_amber()
    {
        var snapshot = BoxSamples.Snapshot();
        var allUp = snapshot with { Services = [.. snapshot.Services.Select(service => service.Unit == "app-dev.lizardbyte.app.Sunshine.service" ? service with { ActiveState = "active", SubState = "running" } : service)] };
        var failed = allUp with { Services = [.. allUp.Services.Select(service => service.Unit == BoxRows.MorningRun ? service with { Note = "last result exit-code" } : service)] };

        var waiting = BoxRows.Services(allUp, Nine);
        var broken = BoxRows.Services(failed, Nine);

        Assert.Equal(("good", "8 of 8 up"), (waiting.Tone, waiting.Answer));
        Assert.Equal("waiting for its timer", Cells(waiting, 5)[1]);
        Assert.Equal(("warning", "7 of 8 up"), (broken.Tone, broken.Answer));
        Assert.Equal("inactive, dead", Cells(broken, 5)[1]);
    }

    [Fact]
    public void The_network_table_names_interfaces_only_and_leaves_the_loopback_out()
    {
        var row = BoxRows.Network(BoxSamples.Snapshot());

        Assert.Equal(["Interface", "In now", "Out now", "Received", "Sent"], row.Table.Columns);
        Assert.Equal(["enp0s31f6", "tailscale0"], row.Table.Rows.Select(cells => cells[0].Text));
        Assert.Equal("17.3 KiB/s in, 708.0 KiB/s out", row.Answer);
        Assert.StartsWith("totals since boot 2.1 GiB received", row.Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_disks_table_shows_each_file_system_and_the_array_on_the_one_it_holds()
    {
        var row = BoxRows.Disks(BoxSamples.Snapshot());

        Assert.Equal(["/ (md126p2)", "ext4", "2.5 TiB", "17.1 GiB", "0.7 %", "active raid0, 6 of 6 active"], Cells(row, 0));
        Assert.Equal("", Cells(row, 1)[5]);
        Assert.Equal("no array", BoxRows.Disks(BoxSamples.Snapshot() with { Disks = [BoxSamples.Snapshot().Disks[1]] }).Answer);
        Assert.Equal("warning", BoxRows.Disks(BoxSamples.Snapshot() with { Disks = [BoxSamples.Snapshot().Disks[0] with { UsedB = 2_300_000_000_000 }] }).Tone);
        Assert.Equal("alarm", BoxRows.Disks(BoxSamples.Snapshot() with { Disks = [BoxSamples.Snapshot().Disks[0] with { RaidState = "inactive raid0" }] }).Tone);
    }

    /// <summary>The 18 December box: / at 90.2 % of 2.7 TiB, about 285 GB free by the keeper's count, the keeper idle, raid0 6 of 6.</summary>
    private static BoxSnapshot Keeper(bool spaceLow = false, string unit = "active", long freeGb = 285, long usedB = 2_726_500_000_000) =>
        BoxSamples.Snapshot() with
        {
            Disks = [BoxSamples.Snapshot().Disks[0] with { SizeB = 3_022_720_548_864, UsedB = usedB }, BoxSamples.Snapshot().Disks[1]],
            SpaceKeeper = new BoxSpaceKeeper(200, 300, 60, spaceLow, unit, freeGb * 1_000_000_000),
        };

    /// <summary>
    /// The space keeper holds / between 200 and 300 GB free, which is 89.9 to 93.3 % of this array, so the old 90 % red
    /// line sat inside its normal band: 90.2 % with the keeper idle is green, and over 90 % alone is never graded on /.
    /// </summary>
    [Fact]
    public void With_the_keeper_idle_a_root_over_ninety_per_cent_is_green_and_says_who_clears_it()
    {
        var row = BoxRows.Disks(Keeper());
        var tight = BoxRows.Disks(Keeper(freeGb: 120, usedB: 2_900_000_000_000));

        Assert.Equal(("good", "good"), (row.Tone, tight.Tone));
        Assert.StartsWith("/ (RAID 0, 6 disks, 2.7 TiB) has 285 GB free · the media drive (/mnt/mediastore) is not reported yet · the space keeper clears it on its own below 200 GB, to 300 GB", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.EndsWith("needs Steve only at SPACE-LOW", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal(2, row.Detail.Count);
    }

    [Fact]
    public void Space_low_or_a_stopped_keeper_under_its_low_line_is_red_and_names_steve_s_action()
    {
        var low = BoxRows.Disks(Keeper(spaceLow: true, freeGb: 55));
        var stopped = BoxRows.Disks(Keeper(unit: "failed", freeGb: 150));

        Assert.Equal("alarm", low.Tone);
        Assert.StartsWith("Needs Steve: SPACE-LOW is written", low.Detail[^1].Text, StringComparison.Ordinal);
        Assert.Equal("alarm", stopped.Tone);
        Assert.StartsWith("Needs Steve: spacekeeper.service is not running", stopped.Detail[^1].Text, StringComparison.Ordinal);
        // A stopped keeper above its low line has nothing to do yet.
        Assert.Equal("good", BoxRows.Disks(Keeper(unit: "inactive", freeGb: 250)).Tone);
    }

    [Fact]
    public void A_day_under_the_keeper_s_low_line_is_amber_and_a_gap_or_one_hour_above_it_is_not()
    {
        var keeper = Keeper(freeGb: 150).SpaceKeeper;
        var now = BoxSamples.Nine;
        IReadOnlyList<ResourceBucket> Day(Func<int, double?> free, int hours = 24) => [.. Enumerable.Range(0, hours * 12).Select(i =>
        {
            var values = new Dictionary<string, double?> { [BoxKeeper.FreeReading] = free(i) };
            return new ResourceBucket(now.AddMinutes(-5 * (hours * 12 - i)), 5, values, values, values, "test");
        })];

        Assert.True(BoxKeeper.LowADay(Day(_ => 150), now, keeper));
        Assert.False(BoxKeeper.LowADay(Day(i => i == 100 ? 210 : 150), now, keeper));
        Assert.False(BoxKeeper.LowADay(Day(_ => 150, hours: 20), now, keeper));
        Assert.False(BoxKeeper.LowADay(Day(_ => 150), now, null));
        var amber = BoxRows.Disks(Keeper(freeGb: 150), lowADay: true);
        Assert.Equal("warning", amber.Tone);
        Assert.StartsWith("Needs nobody: the space keeper is clearing", amber.Detail[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void An_older_agent_keeps_the_eighty_and_ninety_lines_on_root_and_a_failed_member_is_red_either_way()
    {
        var old = BoxRows.Disks(Keeper() with { SpaceKeeper = null });
        var failed = BoxRows.Disks(Keeper() with { Disks = [Keeper().Disks[0] with { MembersActive = 5 }, Keeper().Disks[1]] });

        Assert.Equal("alarm", old.Tone);
        Assert.Contains(" · the media drive (/mnt/mediastore) is not reported yet · the space keeper's state is not read", old.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("alarm", failed.Tone);
        Assert.Contains(failed.Detail, d => d.Text.StartsWith("Needs Steve: the array is not whole", StringComparison.Ordinal));
        Assert.Equal(Math.Round(285_000_000_000 / 1e9, 1), BoxSource.Values(Keeper())[BoxKeeper.FreeReading]);
    }

    [Fact]
    public void The_temperature_table_shows_each_sensors_own_marks_and_none_for_one_without()
    {
        var row = BoxRows.Temps(BoxSamples.Snapshot());
        var gpus = BoxRows.Temps(BoxSamples.Snapshot() with { Temps = [.. BoxSamples.Snapshot().Temps, new("GPU 0", 53, 97, 100), new("GPU 1", 42, 97, 100)] });

        Assert.Equal(["coretemp Package id 0", "41 °C", "high 82 °C, critical 100 °C"], Cells(row, 0));
        Assert.Equal(["acpitz temp1", "30 °C", ""], Cells(row, 1));
        Assert.Equal(["GPU 0", "53 °C", "limit 88 °C, slows at 97 °C, shuts off at 100 °C"], Cells(gpus, 2));
        Assert.Equal("amber at each sensor's own high mark and red at its critical mark; a sensor with no critical mark is red at its high mark with no amber, and one with no mark is never lit; a GPU reads amber at 75 °C and red at NVIDIA's 88 °C limit for the card; a processor's marks come from its sensor, never typed here", row.Detail[0].Text);
        Assert.Equal("no sensor read", BoxRows.Temps(BoxSamples.Snapshot() with { Temps = [] }).Answer);
    }

    [Theory]
    [InlineData(85d, 86d, 100d, "good")]
    [InlineData(86d, 86d, 100d, "warning")]
    [InlineData(99d, 86d, 100d, "warning")]
    [InlineData(100d, 86d, 100d, "alarm")]
    [InlineData(85d, 86d, null, "good")]
    [InlineData(86d, 86d, null, "alarm")]
    [InlineData(99d, null, 100d, "good")]
    [InlineData(99d, null, null, "good")]
    public void A_sensor_reads_amber_at_its_high_mark_and_red_at_its_critical_mark_and_red_at_high_when_it_has_no_critical(double now, double? high, double? critical, string tone) =>
        Assert.Equal(tone, BoxRows.Temps(BoxSamples.Snapshot() with { Temps = [new("coretemp Package id 0", now, high, critical)] }).Tone);

    [Theory]
    [InlineData(74, "good")]
    [InlineData(76, "warning")]
    [InlineData(85, "warning")]
    [InlineData(90, "alarm")]
    public void A_gpu_sensor_reads_amber_at_seventy_five_and_red_at_nvidias_limit(double now, string tone) =>
        Assert.Equal(tone, BoxRows.Temps(BoxSamples.Snapshot() with { Temps = [new("coretemp Package id 0", 41, 86, 100), new("GPU 1", now, 97, 100)] }).Tone);

    [Fact]
    public void The_services_table_says_how_long_each_running_one_has_been_up_and_a_stopped_one_is_blank()
    {
        var row = BoxRows.Services(BoxSamples.Snapshot(), Nine);

        Assert.Equal(["claude-remote-control.service (user)", "active, running", "3 d 0 h", ""], Cells(row, 0));
        Assert.Equal(["theyard-box-agent.service (user)", "active, running", "12 min", ""], Cells(row, 2));
        Assert.Equal("", Cells(row, 3)[2]);
        Assert.Equal("next Sun 06:00", Cells(row, 4)[3]);
        Assert.Equal("alarm", BoxRows.Services(BoxSamples.Snapshot() with { Services = [] }, Nine).Tone);
    }

    [Fact]
    public void The_reporting_row_counts_from_the_later_of_the_snapshot_held_and_the_minute_kept()
    {
        var started = Nine.AddHours(-2);
        var held = BoxRows.Reporting(BoxSamples.Snapshot(Nine.AddMinutes(-10)), Nine.AddMinutes(-1), started, Nine, 50);
        var kept = BoxRows.Reporting(null, Nine.AddMinutes(-2), started, Nine, 50);
        var both = BoxRows.Reporting(BoxSamples.Snapshot(Nine.AddMinutes(-1)), Nine.AddMinutes(-5), started, Nine, 50);

        Assert.Equal(("good", "yes, the newest snapshot 1 min ago"), (held.Tone, held.Answer));
        Assert.Equal(("good", "yes, the newest snapshot 2 min ago"), (kept.Tone, kept.Answer));
        Assert.Equal("good", both.Tone);
        Assert.StartsWith("50 snapshots kept in the last hour", held.Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_hour_the_recorder_keeps_names_the_box_its_parts_and_its_services()
    {
        var snapshots = new MemoryBoxSnapshots();
        snapshots.Accept(BoxSamples.Snapshot());
        var source = new BoxSource(snapshots, new MemoryBoxLive(), new TheYard.Api.Shared.Instance.HostStart(new BoxSamples.Clock(Nine)), new BoxSamples.Clock(Nine));

        var hour = await source.HourAsync(Nine, Nine.AddHours(-1), CancellationToken.None);

        Assert.Equal("WickedAwsome", hour.Facts["host"]);
        Assert.Equal("4", hour.Facts["cores"]);
        Assert.Equal("31.3 GiB", hour.Facts["ram"]);
        Assert.Equal("NVIDIA GeForce RTX 2080, NVIDIA GeForce RTX 2080", hour.Facts["gpus"]);
        Assert.Contains("ssh.service active", hour.Facts["services"], StringComparison.Ordinal);
        Assert.Equal("3", hour.Facts["agent"]);
        Assert.Equal(Nine.AddSeconds(-20), source.Newest?.At);
        Assert.Null(source.LiveAt);
        Assert.Equal(Nine, source.Started);
    }
}
