using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The drives' sizes on the box's card (ADR: The box reports itself, the addendum on the drives' sizes): each drive's long
/// label built from the snapshot and printed by every part that names it, the size tile with both drives on one scale, its
/// empty cases, and the rail back on the processor's figure. One reading a drive: fed a df line that disagrees with agent
/// 6's media reading, every part prints the media reading.
/// </summary>
public sealed class BoxSizesTests
{
    private static readonly DateTimeOffset Nine = BoxSamples.Nine;

    [Fact]
    public void Every_part_prints_each_drive_s_one_reading_with_its_size()
    {
        // df's list says the media drive is 20 TB and 85 % full; agent 6's reading says 18.2 TiB and 8 %. Every part prints agent 6's.
        var report = BoxDisksTests.View(BoxDisksTests.Six(listed: new BoxDisk("/mnt/mediastore", "sdx1", "ext4", 20_000_000_000_000, 17_000_000_000_000, null, null, null)));
        var tile = report.SizeTile!;
        var media = tile.Rows[1];
        var dial = report.LeadDials[1];
        var row = report.Rows.Single(found => found.Key == "disks");

        Assert.Equal(BoxSizes.Title, tile.Title);
        Assert.Equal(("root", "/ (RAID 0, 6 disks, 2.5 TiB)"), (tile.Rows[0].Key, tile.Rows[0].Label));
        Assert.Equal(("media", "media drive (18.2 TiB, sold as 20 TB)"), (media.Key, media.Label));
        Assert.StartsWith($"{dial.Absolute} used · 16.7 TiB free", media.Words, StringComparison.Ordinal);
        Assert.StartsWith("0.0 of 2.5 TiB used · 1.6 TiB free", tile.Rows[0].Words, StringComparison.Ordinal);
        Assert.Equal(dial.Percent, media.Used);
        Assert.Equal((100d, 14d), (media.Length!.Value, tile.Rows[0].Length!.Value));
        Assert.Equal("1.5 of 20.7 TiB in all", tile.Total);
        Assert.Equal("one scale, 18.2 TiB wide", tile.Scale);
        Assert.Contains("the media drive (/mnt/mediastore, 18.2 TiB, sold as 20 TB) has about 18,384 GB free", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.StartsWith($"{tile.Rows[0].Label} has 1,721 GB free", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Contains($"disk {media.Label} space used", report.Chart.Series.Select(series => series.Name));
        Assert.Contains($"media drive 8 % of 18.2 TiB", report.RailTitle, StringComparison.Ordinal);
        Assert.Equal(BoxSizes.Source, tile.Source);
    }

    [Fact]
    public void The_change_is_the_newest_kept_share_less_the_oldest_in_the_day_times_the_size()
    {
        var six = BoxDisksTests.Six();
        var drive = BoxDrives.Media(six);
        var inputs = Day(six, hours: 24, from: 8.0, to: 9.0);
        var short9 = Day(six, hours: 9, from: 8.0, to: 9.0);
        var one = Day(six, hours: 0, from: 8.0, to: 8.0);

        // 1 % of 19,993,137,274,880 bytes is about 186 GiB.
        Assert.Equal(" · up 186 GiB in 24 h", BoxSizes.Change(inputs, drive));
        Assert.Equal(" · up 186 GiB in the last 9 h", BoxSizes.Change(short9, drive));
        Assert.Equal(" · down 186 GiB in 24 h", BoxSizes.Change(Day(six, hours: 24, from: 9.0, to: 8.0), drive));
        Assert.Equal("", BoxSizes.Change(one, drive));
    }

    [Fact]
    public void A_media_drive_not_reported_has_no_bar_and_the_total_says_slash_only()
    {
        var five = BoxSamples.Snapshot() with { AgentVersion = "5", SpaceKeeper = BoxDrivesTests.Keeper };
        var tile = BoxDisksTests.View(five).SizeTile!;

        Assert.Equal(("media drive", "not reported yet", (double?)null, (double?)null), (tile.Rows[1].Label, tile.Rows[1].Words, tile.Rows[1].Used, tile.Rows[1].Length));
        Assert.Equal("0.0 of 2.5 TiB, / only", tile.Total);
        Assert.Equal(100d, tile.Rows[0].Length);
    }

    [Fact]
    public void Before_the_first_snapshot_every_row_says_the_card_s_waiting_words_and_draws_no_bar()
    {
        var drives = BoxDrives.Waiting(BoxSource.Waiting);
        var tile = BoxSizes.Tile(Day(BoxDisksTests.Six(), hours: 24, from: 8, to: 9), drives, BoxSource.Waiting);

        Assert.Equal(BoxSource.Waiting, tile.Total);
        Assert.Equal("", tile.Scale);
        Assert.Equal(["/", "media drive"], tile.Rows.Select(row => row.Label));
        Assert.All(tile.Rows, row => Assert.Equal((BoxSource.Waiting, (double?)null, (double?)null), (row.Words, row.Used, row.Length)));
    }

    [Fact]
    public void A_label_carries_only_the_parts_the_snapshot_read()
    {
        var plain = new BoxDisk("/", "sda2", "ext4", 2_800_000_000_000, 1_000_000_000, null, null, null);
        var levelOnly = plain with { RaidState = "active raid1" };

        Assert.Equal("2.5 TiB", BoxDrives.RootParts(plain, null));
        Assert.Equal("RAID 1, 2.5 TiB", BoxDrives.RootParts(levelOnly, levelOnly));
        Assert.Equal("RAID 0, 6 disks", BoxDrives.RootParts(null, new BoxDisk("/boot/efi", "md126p1", "vfat", 1, 1, "active raid0", 6, 6)));
        Assert.Equal("Disk /, 2.5 TiB", BoxDrives.Root(BoxSamples.Snapshot() with { Disks = [plain] }, lowADay: false).Name);
        Assert.Equal("/ (2.5 TiB)", BoxDrives.Root(BoxSamples.Snapshot() with { Disks = [plain] }, lowADay: false).Label);
    }

    [Fact]
    public void The_box_declares_no_rail_figures_so_the_rail_prints_the_processor_and_the_chart_names_no_colour()
    {
        var report = BoxDisksTests.View(BoxDisksTests.Six());

        Assert.Empty(report.RailFigures);
        Assert.Equal("Processor, all cores", report.Dials[0].Name);
        Assert.Equal(report.Dials[0].Big, report.Headline);
        Assert.DoesNotMatch(@"\b(teal|gold|green)\b", report.Chart.Legend);
        Assert.Equal(["disk-chart-root", "disk-chart-media"], report.Chart.Series.Where(series => series.Drive is not null).Select(series => series.Hook));
    }

    [Fact]
    public void Every_part_of_the_box_card_that_names_a_drive_has_a_rules_entry()
    {
        var report = BoxDisksTests.View(BoxDisksTests.Six());
        var parts = CardRules.All.Where(rule => rule.Card == "box").SelectMany(rule => rule.Part.Split(" | ")).ToHashSet(StringComparer.Ordinal);
        string[] named = [.. report.LeadDials.Select(dial => CardEvidence.LeadPart(dial.Name)), report.DayTile!.Title, report.SizeTile!.Title, .. report.Chart.Series.Select(series => series.Hook).OfType<string>()];

        Assert.All(named, part => Assert.Contains(part, parts));
    }

    /// <summary>A day of five-minute buckets on the media reading, from one share to another, the last <paramref name="hours"/> hours kept.</summary>
    private static ResourceCardInputs Day(BoxSnapshot snapshot, int hours, double from, double to)
    {
        var values = BoxSource.Values(snapshot);
        int count = hours * 12 + 1;
        var day = Enumerable.Range(0, count).Select(i =>
        {
            double share = count == 1 ? from : from + (to - from) * i / (count - 1);
            var means = new Dictionary<string, double?>(values) { [BoxDrives.MediaReading] = share };
            return new ResourceBucket(Nine.AddMinutes(-5 * (count - 1 - i)), 5, means, means, means, "test");
        }).ToList();
        return new ResourceCardInputs("24h", TimeSpan.FromDays(1), Nine, new PlanHistoryAvailability(true, "kept in the test"), [], day, day, [], null);
    }
}
