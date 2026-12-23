using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The box's two drives, each read once (ADR: The box reports itself, the addendum on the disks at the front): "/" on the
/// space keeper's lines with its low line placed from the snapshot, the media drive on the file system lines and found by
/// its mount point, information and never green before agent 6 reports it, and the kept readings beside them.
/// </summary>
public sealed class BoxDrivesTests
{
    /// <summary>The media drive as agent 6 reads it on 22 December 2026: df's size, used and avail for /mnt/mediastore.</summary>
    public static readonly BoxDrive Mediastore = new("/mnt/mediastore", 19_993_137_274_880, 1_609_494_151_168, 18_383_626_346_496);

    /// <summary>The keeper as agent 5 reads it: low 200, high 300, stop 60, active, 1,721 GB free.</summary>
    public static readonly BoxSpaceKeeper Keeper = new(200, 300, 60, false, "active", 1_721_000_000_000);

    /// <summary>A snapshot from agent 6 with the keeper and the media drive.</summary>
    public static BoxSnapshot Six(BoxDrive? media = null) => BoxSamples.Snapshot() with { AgentVersion = "6", SpaceKeeper = Keeper, Media = media ?? Mediastore };

    [Fact]
    public void Root_reads_its_share_its_keeper_free_space_and_places_the_low_line_from_the_keeper_and_the_size()
    {
        var root = BoxDrives.Root(Six(), lowADay: false);

        Assert.Equal("Disk /, RAID 0, 6 disks, 2.5 TiB", root.Name);
        Assert.Equal("/ (RAID 0, 6 disks, 2.5 TiB)", root.Label);
        Assert.Equal(0.66, root.Percent);
        Assert.Equal(Keeper.FreeB, root.FreeB);
        Assert.Equal("1,721", root.FreeGb);
        Assert.Equal("good", root.Tone);
        // 200 GB of the sample's 2,800 GB is 7.14 %, so the low line sits at 92.9 % used.
        Assert.Equal(92.9, root.Low);
        Assert.Null(root.Amber);
        Assert.StartsWith("Fine: 1,721 GB free, well above the space keeper's 200 GB low line", root.Words, StringComparison.Ordinal);
        Assert.Equal("0.0 of 2.5 TiB", BoxDrives.UsedOfSize(root));
    }

    [Fact]
    public void Root_reads_the_keeper_s_tone_and_a_broken_array_is_red_whatever_the_keeper_says()
    {
        var spaceLow = BoxDrives.Root(Six() with { SpaceKeeper = Keeper with { SpaceLow = true, FreeB = 50_000_000_000 } }, lowADay: false);
        var lowADay = BoxDrives.Root(Six() with { SpaceKeeper = Keeper with { FreeB = 150_000_000_000 } }, lowADay: true);
        var snapshot = Six();
        var broken = BoxDrives.Root(snapshot with { Disks = [snapshot.Disks[0] with { MembersActive = 5 }, snapshot.Disks[1]] }, lowADay: false);

        Assert.Equal(("alarm", true), (spaceLow.Tone, spaceLow.Words.StartsWith("Needs Steve: SPACE-LOW", StringComparison.Ordinal)));
        Assert.Equal(("warning", true), (lowADay.Tone, lowADay.Words.StartsWith("Needs nobody: ", StringComparison.Ordinal)));
        Assert.Equal(("alarm", true), (broken.Tone, broken.Words.StartsWith("Needs Steve: the array is not whole", StringComparison.Ordinal)));
    }

    [Fact]
    public void Root_from_an_agent_before_the_keeper_stays_on_the_eighty_and_ninety_lines()
    {
        var snapshot = BoxSamples.Snapshot();
        var full = BoxDrives.Root(snapshot with { Disks = [snapshot.Disks[0] with { UsedB = 2_550_000_000_000 }] }, lowADay: false);

        Assert.Equal((80d, 90d), (full.Amber!.Value, full.Red!.Value));
        Assert.Null(full.Low);
        Assert.Equal("alarm", full.Tone);
        Assert.StartsWith("Needs Steve: ", full.Words, StringComparison.Ordinal);
    }

    [Fact]
    public void The_media_drive_is_found_by_its_mount_named_by_its_read_size_and_graded_on_eighty_and_ninety()
    {
        var media = BoxDrives.Media(Six());
        var amber = BoxDrives.Media(Six(Mediastore with { UsedB = 16_500_000_000_000 }));
        var red = BoxDrives.Media(Six(Mediastore with { UsedB = 18_200_000_000_000 }));

        Assert.Equal("Media drive, 18.2 TiB (sold as 20 TB)", media.Name);
        Assert.Equal("media drive (18.2 TiB, sold as 20 TB)", media.Label);
        Assert.Equal("/mnt/mediastore", media.Mount);
        Assert.Equal(8.05, media.Percent);
        Assert.Equal("18,384", media.FreeGb);
        Assert.Equal("good", media.Tone);
        Assert.Equal("Fine: 18,384 GB free, under the 80 % amber line", media.Words);
        Assert.Equal("1.5 of 18.2 TiB", BoxDrives.UsedOfSize(media));
        Assert.Equal(("warning", "alarm"), (amber.Tone, red.Tone));
        Assert.StartsWith("Needs Steve: ", red.Words, StringComparison.Ordinal);
    }

    [Fact]
    public void Before_agent_6_reports_the_media_drive_reads_information_never_green_and_says_how_to_read_it()
    {
        var media = BoxDrives.Media(BoxSamples.Snapshot() with { AgentVersion = "5" });

        Assert.False(media.Read);
        Assert.Equal("info", media.Tone);
        Assert.Equal("Media drive", media.Name);
        Assert.Equal("Not read: the box has not reported /mnt/mediastore (agent 5; install agent 6)", media.Words);
        Assert.Equal("not reported yet", BoxDrives.UsedOfSize(media));
        Assert.Equal("not read", media.FreeGb);
    }

    [Fact]
    public void A_kept_minute_holds_both_drives_and_the_media_drive_is_null_until_agent_6()
    {
        var six = BoxSource.Values(Six());
        var five = BoxSource.Values(BoxSamples.Snapshot());

        Assert.Contains(BoxDrives.MediaReading, BoxSource.Readings);
        Assert.Equal(BoxDrives.Root(Six(), false).Percent, six[BoxDrives.RootReading]);
        Assert.Equal(BoxDrives.Media(Six()).Percent, six[BoxDrives.MediaReading]);
        Assert.Null(five[BoxDrives.MediaReading]);
    }

    [Fact]
    public void A_media_drive_with_a_negative_count_or_no_mount_is_refused()
    {
        Assert.Null(BoxSnapshotRules.Validate(Six(), BoxSamples.Nine));
        Assert.Equal("every byte count and rate is zero or more.", BoxSnapshotRules.Validate(Six(Mediastore with { FreeB = -1 }), BoxSamples.Nine));
        Assert.Equal("media.mount is 1 to 64 characters.", BoxSnapshotRules.Validate(Six(Mediastore with { Mount = "" }), BoxSamples.Nine));
    }
}
