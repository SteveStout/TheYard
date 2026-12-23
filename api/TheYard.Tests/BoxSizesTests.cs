using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The drives' sizes on the box's card (ADR: The box reports itself, the addendum on the drives' sizes, and its addendum on
/// the size tile folded into the labels): each drive's long label built from the snapshot and printed by every part that
/// names it, the parts a drive not read prints, and the rail back on the processor's figure. One reading a drive: fed a df
/// line that disagrees with agent 6's media reading, every part prints the media reading.
/// </summary>
public sealed class BoxSizesTests
{
    [Fact]
    public void Every_part_prints_each_drive_s_one_reading_with_its_size()
    {
        // df's list says the media drive is 20 TB and 85 % full; agent 6's reading says 18.2 TiB and 8 %. Every part prints agent 6's.
        var report = BoxDisksTests.View(BoxDisksTests.Six(listed: new BoxDisk("/mnt/mediastore", "sdx1", "ext4", 20_000_000_000_000, 17_000_000_000_000, null, null, null)));
        var drives = report.DayTile!.Drives;
        var row = report.Rows.Single(found => found.Key == "disks");

        Assert.Equal([("root", "/ (RAID 0, 6 disks, 2.5 TiB)"), ("media", "media drive (18.2 TiB, sold as 20 TB)")], drives.Select(drive => (drive.Key, drive.Label)));
        Assert.Equal(["1 %", "8 %"], report.LeadDials.Select(dial => dial.Big));
        Assert.Contains("the media drive (/mnt/mediastore, 18.2 TiB, sold as 20 TB) has about 18,384 GB free", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.StartsWith($"{drives[0].Label} has 1,721 GB free", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Contains($"disk {drives[1].Label} space used", report.Chart.Series.Select(series => series.Name));
        Assert.Contains("media drive 8 % of 18.2 TiB", report.RailTitle, StringComparison.Ordinal);
    }

    [Fact]
    public void The_card_sends_no_size_tile_the_percent_tile_s_key_carries_each_drive_s_total()
    {
        var report = BoxDisksTests.View(BoxDisksTests.Six());
        string wire = System.Text.Json.JsonSerializer.Serialize(report, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower });

        Assert.DoesNotContain("size_tile", wire, StringComparison.Ordinal);
        Assert.DoesNotContain("Disk space, used of total", wire, StringComparison.Ordinal);
        Assert.All(report.DayTile!.Drives, drive => Assert.Matches(@"\d+\.\d TiB", drive.Label));
    }

    [Fact]
    public void A_media_drive_not_reported_is_named_without_a_size_in_every_part()
    {
        var five = BoxSamples.Snapshot() with { AgentVersion = "5", SpaceKeeper = BoxDrivesTests.Keeper };
        var report = BoxDisksTests.View(five);
        var media = report.DayTile!.Drives[1];

        Assert.Equal(("media drive", "media drive"), (media.Short, media.Label));
        Assert.NotNull(media.NotDrawn);
        Assert.EndsWith("media drive not read", report.RailTitle, StringComparison.Ordinal);
        Assert.DoesNotContain("TiB", report.LeadDials[1].Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Before_the_first_snapshot_every_drive_has_its_short_name_and_the_rail_has_no_title()
    {
        var drives = BoxDrives.Waiting(BoxSource.Waiting);

        Assert.Equal(["/", "media drive"], drives.Select(drive => drive.Label));
        Assert.All(drives, drive => Assert.Equal(("", false), (drive.SizeTib, drive.Read)));
        Assert.Equal("0.0 TiB", BoxDrives.Tib(0));
        Assert.Equal("18.2 TiB", BoxDrives.Tib(19_993_137_274_880));
        Assert.Equal("", BoxDrives.Tib(null));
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
        string[] named = [.. report.LeadDials.Select(dial => CardEvidence.LeadPart(dial.Name)), report.DayTile!.Title, .. report.Chart.Series.Select(series => series.Hook).OfType<string>()];

        Assert.All(named, part => Assert.Contains(part, parts));
    }
}
