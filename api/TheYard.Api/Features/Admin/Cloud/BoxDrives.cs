// The box's two drives, read once (ADR: The box reports itself, the addendum on the disks at the front): "/", the array
// the space keeper keeps, and the media drive, found by its mount point. Each drive is ONE reading, its share, its sizes,
// its free space, its tone and its words, and every part of the card that speaks of a drive (its dial, the disks row, the
// live tile, its history and the rail) reads it from here, so no two of them can disagree about the same snapshot.
using System.Globalization;
using System.Text.RegularExpressions;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-drives
/// <summary>One drive's reading, as every part of the box's card prints it.</summary>
/// <param name="Key">"root" or "media".</param>
/// <param name="Name">The dial's name: "Disk /, RAID 0, 6 disks, 2.7 TiB" or "Media drive, 18.2 TiB (sold as 20 TB)"; every part of it is read, never typed.</param>
/// <param name="Mount">Where it is mounted.</param>
/// <param name="Percent">Used over size as the box reports it, two places; null when the drive is not read.</param>
/// <param name="UsedB">Bytes used; null when not read.</param>
/// <param name="SizeB">Its size in bytes; null when not read.</param>
/// <param name="FreeB">What a program could still write: the keeper's count on "/", df's avail on the media drive; null when not read.</param>
/// <param name="Tone">good, info, warning or alarm, by the drive's own rule.</param>
/// <param name="Low">On "/" graded by the keeper, where its low line of free space sits as a share used; null otherwise.</param>
/// <param name="Amber">The generic amber line, on a drive graded by the file system lines; null on "/" graded by the keeper.</param>
/// <param name="Red">The generic red line, the same way.</param>
/// <param name="Words">What the drive needs, or that it is fine and why, or that it is not read: the dial's evidence before its line.</param>
public sealed record BoxDriveReading(string Key, string Name, string Mount, double? Percent, long? UsedB, long? SizeB, long? FreeB, string Tone, double? Low, double? Amber, double? Red, string Words)
{
    /// <summary>True when the box reported the drive.</summary>
    public bool Read => Percent is not null;

    /// <summary>Free space in whole GB of 1e9 bytes, as the disks row prints it: "1,743".</summary>
    public string FreeGb => FreeB is { } free ? (free / 1e9).ToString("N0", CultureInfo.InvariantCulture) : "not read";

    /// <summary>The drive's name in a figure: "/" or "media drive".</summary>
    public string Short => Key == "root" ? "/" : "media drive";

    /// <summary>What the snapshot says the drive is, in the words its label carries: "RAID 0, 6 disks, 2.7 TiB" or "18.2 TiB, sold as 20 TB"; empty when nothing is read.</summary>
    public string Parts { get; init; } = "";

    /// <summary>The drive's one long label, printed everywhere a drive is named: "/ (RAID 0, 6 disks, 2.7 TiB)" or "media drive (18.2 TiB, sold as 20 TB)".</summary>
    public string Label => Parts.Length == 0 ? Short : $"{Short} ({Parts})";

    /// <summary>Its size in TiB to one place, as df reports it: "2.7 TiB"; empty when not read.</summary>
    public string SizeTib => BoxDrives.Tib(SizeB);
}

/// <summary>The box's two drives, each read once from a snapshot.</summary>
public static partial class BoxDrives
{
    /// <summary>Where the box agent finds the media drive (MEDIA_MOUNT in scripts/box-agent): by its mount point, never its device.</summary>
    public const string MediaMount = "/mnt/mediastore";

    /// <summary>The kept reading of "/"'s share used.</summary>
    public const string RootReading = "disk_root";

    /// <summary>The kept reading of the media drive's share used, from agent 6.</summary>
    public const string MediaReading = "disk_media";

    /// <summary>The agent version that first reports the media drive.</summary>
    public const string MediaAgent = "6";

    private const double TiB = 1024d * 1024 * 1024 * 1024;

    /// <summary>A share used of a size, two places; null for a size of nothing.</summary>
    public static double? Share(long used, long size) => size > 0 ? Math.Round(100.0 * used / size, 2) : null;

    /// <summary>"/": red when the array is not whole; on the space keeper's lines when the snapshot carries them, else on the file system lines.</summary>
    /// <param name="snapshot">The newest snapshot.</param>
    /// <param name="lowADay">True when "/" has stayed under the keeper's low line for a day of kept minutes.</param>
    public static BoxDriveReading Root(BoxSnapshot snapshot, bool lowADay)
    {
        var disk = snapshot.Disks.FirstOrDefault(found => found.Mount == "/");
        var array = snapshot.Disks.FirstOrDefault(found => found.RaidState is not null);
        string parts = RootParts(disk, array);
        string name = parts.Length == 0 ? "Disk /" : $"Disk /, {parts}";
        if (disk is null)
        {
            return new("root", name, "/", null, null, null, null, "info", null, null, null, "Not read: the box's snapshot names no file system at /") { Parts = parts };
        }
        double? share = Share(disk.UsedB, disk.SizeB);
        var keeper = snapshot.SpaceKeeper;
        bool broken = BrokenArray(array);
        if (keeper is null)
        {
            var (amber, red) = CloudThresholds.BoxFileSystem;
            string lines = broken || share >= red ? "alarm" : share >= amber ? "warning" : "good";
            long free = Math.Max(0, disk.SizeB - disk.UsedB);
            return new("root", name, "/", share, disk.UsedB, disk.SizeB, free, lines, null, amber, red,
                broken ? ArrayWords : lines == "good" ? $"Fine: {Gb(free)} GB free, under the {amber:0} % amber line" : $"Needs Steve: the files on /; nothing on the box clears it on its own below its {amber:0} % line")
            { Parts = parts };
        }
        string tone = broken ? "alarm" : BoxKeeper.Tone(keeper, lowADay);
        double? low = disk.SizeB > 0 ? Math.Round(100 - 100.0 * keeper.LowGb * 1e9 / disk.SizeB, 1) : null;
        string words = broken ? ArrayWords
            : BoxKeeper.Action(keeper, lowADay) is { } action ? action
            : $"Fine: {Gb(keeper.FreeB)} GB free, {(keeper.FreeB / 1e9 >= keeper.HighGb ? "well above" : "above")} the space keeper's {keeper.LowGb:0} GB low line";
        return new("root", name, "/", share, disk.UsedB, disk.SizeB, keeper.FreeB, tone, low, null, null, words) { Parts = parts };
    }

    /// <summary>The media drive: on the file system lines, amber from 80 % and red at 90 %; information, never green, until agent 6 reports it.</summary>
    /// <param name="snapshot">The newest snapshot.</param>
    public static BoxDriveReading Media(BoxSnapshot snapshot)
    {
        var (amber, red) = CloudThresholds.BoxFileSystem;
        if (snapshot.Media is not { } drive || Share(drive.UsedB, drive.SizeB) is not { } share)
        {
            return new("media", "Media drive", MediaMount, null, null, null, null, "info", null, amber, red,
                $"Not read: the box has not reported {MediaMount} (agent {snapshot.AgentVersion}; install agent {MediaAgent})");
        }
        string tone = share >= red ? "alarm" : share >= amber ? "warning" : "good";
        string words = tone == "good"
            ? $"Fine: {Gb(drive.FreeB)} GB free, under the {amber:0} % amber line"
            : $"Needs Steve: the files on the media drive ({drive.Mount}); nothing on the box clears it on its own";
        string size = Tib(drive.SizeB), sold = string.Create(CultureInfo.InvariantCulture, $"{drive.SizeB / 1e12:0} TB");
        return new("media", $"Media drive, {size} (sold as {sold})", drive.Mount, share, drive.UsedB, drive.SizeB, drive.FreeB, tone, null, amber, red, words) { Parts = $"{size}, sold as {sold}" };
    }

    /// <summary>Both drives before the box's first snapshot: information, waiting, never green.</summary>
    /// <param name="words">What the card says while it waits.</param>
    public static IReadOnlyList<BoxDriveReading> Waiting(string words) =>
    [
        new("root", "Disk /", "/", null, null, null, null, "info", null, null, null, $"Not read: {words}"),
        new("media", "Media drive", MediaMount, null, null, null, null, "info", null, CloudThresholds.BoxFileSystem.Amber, CloudThresholds.BoxFileSystem.Red, $"Not read: {words}"),
    ];

    /// <summary>"1.0 of 2.7 TiB": used of size, one unit for both.</summary>
    /// <param name="reading">The drive's reading.</param>
    public static string UsedOfSize(BoxDriveReading reading) =>
        reading.UsedB is { } used && reading.SizeB is { } size
            ? string.Create(CultureInfo.InvariantCulture, $"{used / TiB:0.0} of {size / TiB:0.0} TiB")
            : "not reported yet";

    /// <summary>A size in TiB to one place: "2.7 TiB"; empty for none.</summary>
    /// <param name="bytes">The size in bytes.</param>
    public static string Tib(long? bytes) => bytes is { } size ? string.Create(CultureInfo.InvariantCulture, $"{size / TiB:0.0} TiB") : "";

    /// <summary>
    /// What the snapshot says "/" is: the array's level from its state ("active raid0" prints "RAID 0"), its disks from
    /// its members, and the file system's size as df reports it. A part the snapshot does not carry is left out.
    /// </summary>
    /// <param name="disk">The file system at "/", or null.</param>
    /// <param name="array">The file system on the array, or null off one.</param>
    public static string RootParts(BoxDisk? disk, BoxDisk? array)
    {
        var on = disk?.RaidState is not null ? disk : array;
        var level = on?.RaidState is { } state ? RaidLevel().Match(state) : null;
        string?[] parts =
        [
            level is { Success: true } ? $"RAID {level.Groups[1].Value}" : null,
            on?.Members is > 0 and var members ? $"{members} disks" : null,
            disk is null ? null : Tib(disk.SizeB),
        ];
        return string.Join(", ", parts.Where(part => !string.IsNullOrEmpty(part)));
    }

    /// <summary>True when the array is missing a member, has a failed one, or reads inactive or degraded.</summary>
    /// <param name="array">The file system on the array, or null off one.</param>
    public static bool BrokenArray(BoxDisk? array) =>
        array is not null && (array.MembersActive < array.Members || array.RaidState!.Contains("(F)", StringComparison.Ordinal)
            || array.RaidState.Contains("inactive", StringComparison.OrdinalIgnoreCase) || array.RaidState.Contains("degraded", StringComparison.OrdinalIgnoreCase));

    private const string ArrayWords = "Needs Steve: the array is not whole; mdadm --detail /dev/md126 names the member";

    [GeneratedRegex(@"raid(\d+)", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex RaidLevel();

    private static string Gb(long bytes) => (bytes / 1e9).ToString("N0", CultureInfo.InvariantCulture);
}
// #endregion box-drives
