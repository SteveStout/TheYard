using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The disks at the front of the box's card (ADR: The box reports itself, the addendum on the disks at the front): a dial
/// a drive ahead of the processor, "/" with the keeper's low line and the media drive with 80 and 90; a day tile; the
/// media drive's State cell and the detail naming both drives' free space; and the rail printing both figures. One
/// reading a drive: fed a df line that disagrees with agent 6's media reading, every part prints the media reading.
/// </summary>
public sealed class BoxDisksTests
{
    private static readonly DateTimeOffset Nine = BoxSamples.Nine;

    private static ResourceCardInputs Inputs(BoxSnapshot snapshot)
    {
        var values = BoxSource.Values(snapshot);
        var lastHour = Enumerable.Range(0, 30).Select(i => new ResourceMinute(Nine.AddMinutes(i - 31), values, "test")).ToList();
        var day = Enumerable.Range(0, 288).Select(i => new ResourceBucket(Nine.AddMinutes(-5 * (288 - i)), 5, values, values, values, "test")).ToList();
        return new ResourceCardInputs("24h", TimeSpan.FromDays(1), Nine, new PlanHistoryAvailability(true, "kept in the test"), lastHour, day, day, [], null);
    }

    internal static CloudReport View(BoxSnapshot snapshot)
    {
        var snapshots = new MemoryBoxSnapshots();
        snapshots.Accept(snapshot);
        var box = new BoxSource(snapshots, new MemoryBoxLive(), new TheYard.Api.Shared.Instance.HostStart(new BoxSamples.Clock(Nine.AddHours(-2))), new BoxSamples.Clock(Nine));
        return CardEvidence.Attach(CardFrame.Complete(BoxCard.View(Inputs(snapshot), box) with { ReadAgeSeconds = 30 }, "the box's own snapshot"), "box");
    }

    /// <summary>Agent 6's snapshot, df's own list carrying the media drive as agent 5 sent it.</summary>
    internal static BoxSnapshot Six(BoxDrive? media = null, BoxDisk? listed = null)
    {
        var six = BoxDrivesTests.Six(media);
        return six with { Disks = [.. six.Disks, listed ?? new BoxDisk("/mnt/mediastore", "sdx1", "ext4", 19_993_137_274_880, 1_609_494_151_168, null, null, null)] };
    }

    private static CloudRow Disks(CloudReport report) => report.Rows.Single(row => row.Key == "disks");

    [Fact]
    public void The_disk_dials_come_first_slash_then_the_media_drive_each_with_its_share_its_size_and_its_free_space()
    {
        var report = View(Six());

        Assert.Equal(["Disk /, RAID 0, 6 disks, 2.5 TiB", "Media drive, 18.2 TiB (sold as 20 TB)"], report.LeadDials.Select(dial => dial.Name));
        Assert.Equal(["root", "media"], report.LeadDials.Select(dial => dial.Key));
        Assert.Equal(["Processor, all cores", "Memory"], report.Dials.Select(dial => dial.Name));
        var (root, media) = (report.LeadDials[0], report.LeadDials[1]);
        Assert.Equal(("1 %", "0.0 of 2.5 TiB"), (root.Big, root.Absolute));
        Assert.Equal(("8 %", "1.5 of 18.2 TiB"), (media.Big, media.Absolute));
        Assert.Contains("1,721 GB free", root.Evidence, StringComparison.Ordinal);
        Assert.Contains("18,384 GB free", media.Evidence, StringComparison.Ordinal);
        Assert.All(report.LeadDials, dial => Assert.NotNull(dial.Source));
    }

    [Fact]
    public void The_root_dial_reads_the_keeper_s_low_line_and_its_evidence_at_every_tone()
    {
        var fine = View(Six()).LeadDials[0];
        var spaceLow = View(Six() with { SpaceKeeper = BoxDrivesTests.Keeper with { SpaceLow = true, FreeB = 40_000_000_000 } });

        Assert.Equal(92.9, fine.Low);
        Assert.Null(fine.Amber);
        Assert.Equal("good", fine.Tone);
        Assert.Matches(@"^Fine: 1,721 GB free, well above the space keeper's 200 GB low line \(the line: ADR-127, the box reports itself; read \d\d:\d\d Central\)$", fine.Evidence);
        Assert.Equal("alarm", spaceLow.LeadDials[0].Tone);
        Assert.StartsWith("Needs Steve: SPACE-LOW is written", spaceLow.LeadDials[0].Evidence, StringComparison.Ordinal);
        Assert.Equal("alarm", Disks(spaceLow).Tone);
        Assert.Equal("red", spaceLow.Tone);
    }

    [Fact]
    public void The_media_dial_turns_at_eighty_and_ninety_and_the_row_and_the_card_turn_with_it()
    {
        var media = BoxDrivesTests.Mediastore;
        var amber = View(Six(media with { UsedB = 16_500_000_000_000 }));
        var red = View(Six(media with { UsedB = 18_200_000_000_000 }));

        Assert.Equal((80d, 90d), (amber.LeadDials[1].Amber!.Value, amber.LeadDials[1].Red!.Value));
        Assert.Equal(("warning", "warning"), (amber.LeadDials[1].Tone, Disks(amber).Tone));
        Assert.Equal(("alarm", "alarm", "red"), (red.LeadDials[1].Tone, Disks(red).Tone, red.Tone));
        Assert.StartsWith("Needs Steve: the files on the media drive", red.LeadDials[1].Evidence, StringComparison.Ordinal);
        Assert.Contains("(the line: any other file system, amber 80 %, red 90 %", red.LeadDials[1].Evidence, StringComparison.Ordinal);
        Assert.Contains(Disks(red).Detail, line => line.Text.StartsWith("Needs Steve: ", StringComparison.Ordinal));
    }

    [Fact]
    public void Dial_row_tile_and_rail_print_one_reading_per_drive()
    {
        // df's list says the media drive is 85 % full; agent 6's reading says 8 %. Every part must print agent 6's.
        var report = View(Six(listed: new BoxDisk("/mnt/mediastore", "sdx1", "ext4", 20_000_000_000_000, 17_000_000_000_000, null, null, null)));
        var row = Disks(report);
        var cells = row.Table.Rows[row.Table.Hooks.Single().Row];

        Assert.Equal("8 %", report.LeadDials[1].Big);
        Assert.Equal("good", row.Tone);
        Assert.Equal("8.1 %", cells[4].Text);
        Assert.Equal("mounted at /mnt/mediastore, about 18,384 GB free", cells[5].Text);
        Assert.Equal(new CloudCellHook(2, 5, "disk-state-media"), row.Table.Hooks.Single());
        Assert.Equal("disk-row", row.Hook);
        Assert.StartsWith("/ (RAID 0, 6 disks, 2.5 TiB) has 1,721 GB free · the media drive (/mnt/mediastore, 18.2 TiB, sold as 20 TB) has about 18,384 GB free · the space keeper clears it", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("/ 0.7 % · media drive 8.1 %", report.DayTile!.Figures);
        Assert.Equal(["/ (RAID 0, 6 disks, 2.5 TiB)", "media drive (18.2 TiB, sold as 20 TB)"], report.DayTile.Lines.Select(line => line.Name));
        Assert.Equal([("root", "/", "0.7 %"), ("media", "media drive", "8.1 %")], report.DayTile.Drives.Select(drive => (drive.Key, drive.Short, drive.Figure)));
        Assert.All(report.DayTile.Lines[1].Values, value => Assert.Equal(report.LeadDials[1].Percent, value));
        Assert.Equal(288, report.DayTile.Lines[0].Values.Count);
        Assert.Equal(report.Dials[0].Big, report.Headline);
        Assert.Equal($"WickedAwsome: processor {report.Dials[0].Big}; disks: / 1 % of 2.5 TiB, media drive 8 % of 18.2 TiB", report.RailTitle);
    }

    [Fact]
    public void Before_agent_6_the_media_parts_read_not_read_and_never_green()
    {
        var five = BoxSamples.Snapshot() with { AgentVersion = "5", SpaceKeeper = BoxDrivesTests.Keeper };
        var report = View(five with { Disks = [.. five.Disks, new BoxDisk("/mnt/mediastore", "sdx1", "ext4", 19_993_137_274_880, 1_609_494_151_168, null, null, null)] });
        var media = report.LeadDials[1];
        var row = Disks(report);

        Assert.Equal(("Media drive", "not read", "info", (double?)null), (media.Name, media.Big, media.Tone, media.Percent));
        Assert.StartsWith("Not read: the box has not reported /mnt/mediastore (agent 5; install agent 6)", media.Evidence, StringComparison.Ordinal);
        Assert.Equal("not reported yet", row.Table.Rows[row.Table.Hooks.Single().Row][5].Text);
        Assert.Contains("the media drive (/mnt/mediastore) is not reported yet", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal(["/ (RAID 0, 6 disks, 2.5 TiB)"], report.DayTile!.Lines.Select(line => line.Name));
        Assert.StartsWith("media drive not drawn: the box has not reported", report.DayTile.Drives[1].NotDrawn, StringComparison.Ordinal);
        Assert.Equal("/ 0.7 % · media drive not reported", report.DayTile.Figures);
        Assert.Contains("media drive not drawn: the box has not reported /mnt/mediastore", report.DayTile.Legend, StringComparison.Ordinal);
        Assert.Equal(report.Dials[0].Big, report.Headline);
        Assert.Equal($"WickedAwsome: processor {report.Dials[0].Big}; disks: / 1 % of 2.5 TiB, media drive not read", report.RailTitle);
        Assert.Equal("good", row.Tone);
    }

    [Fact]
    public void Before_agent_6_a_full_media_drive_in_df_s_list_keeps_its_amber_no_tone_gets_kinder()
    {
        var five = BoxSamples.Snapshot() with { AgentVersion = "5", SpaceKeeper = BoxDrivesTests.Keeper };
        var report = View(five with { Disks = [.. five.Disks, new BoxDisk("/mnt/mediastore", "sdx1", "ext4", 20_000_000_000_000, 17_000_000_000_000, null, null, null)] });

        Assert.Equal("warning", Disks(report).Tone);
        Assert.Equal("info", report.LeadDials[1].Tone);
    }

    [Fact]
    public void Both_drives_histories_follow_the_window_as_panels_of_their_own_with_no_line_and_no_rolls()
    {
        var report = View(Six());
        var five = View(BoxSamples.Snapshot() with { AgentVersion = "5", SpaceKeeper = BoxDrivesTests.Keeper });
        var disks = report.Chart.Series.Where(series => series.Drive is not null).ToList();
        var waiting = five.Chart.Series.Single(series => series.Hook == "disk-chart-media");

        Assert.StartsWith("Processor, memory, the GPUs, the temperatures and the disks, ", report.Chart.Title, StringComparison.Ordinal);
        Assert.Equal(["cpu", "memory", "GPU hot (bottom) load", "GPU steady (top) load", "CPU temperature", "GPU hot (bottom) temperature", "GPU steady (top) temperature", "disk / (RAID 0, 6 disks, 2.5 TiB) space used", "disk media drive (18.2 TiB, sold as 20 TB) space used"], report.Chart.Series.Select(series => series.Name));
        Assert.Equal(["disk-chart-root", "disk-chart-media"], report.Chart.Series.TakeLast(2).Select(series => series.Hook));
        Assert.Equal(["disk-chart-root", "disk-chart-media"], disks.Select(series => series.Hook));
        Assert.All(disks, series => Assert.Equal((false, (double?)null, (double?)null), (series.Marks, series.Amber, series.Red)));
        Assert.Equal(["root", "media"], disks.Select(series => series.Drive));
        Assert.Equal(288, disks[1].Points.Count);
        Assert.All(disks[1].Points, point => Assert.Equal(report.LeadDials[1].Percent, point.Value));
        Assert.Equal("disk media drive space used", waiting.Name);
        Assert.All(waiting.Points, point => Assert.Null(point.Value));
        Assert.Equal("history starts when agent 6 reports", waiting.Empty);
    }

    [Fact]
    public void Every_other_card_keeps_its_first_dial_on_the_rail_and_no_lead_dials()
    {
        var plain = CardFrame.Complete(View(Six()) with { RailFigures = [], LeadDials = [] }, null);

        Assert.Equal(plain.Dials[0].Big, plain.Headline);
    }
}
