// The size tile on the box's card (ADR: The box reports itself, the addendum on the drives' sizes): each drive's space
// used of its total, both on one scale so a bar's length is the drive's size, its free space and how much it grew in the
// last day of kept buckets, and the total of both. Every figure is the drive's one reading (BoxDrives), so the tile, the
// dial, the percent tile, the history and the row print the same snapshot.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-sizes
/// <summary>The box's size tile, from the drives' readings and the kept day.</summary>
public static class BoxSizes
{
    /// <summary>The tile's title.</summary>
    public const string Title = "Disk space, used of total";

    /// <summary>Where the tile is read.</summary>
    public const string Source = "df, in the box's snapshot; the change from the kept minutes disk_root and disk_media";

    private const double TiB = 1024d * 1024 * 1024 * 1024;
    private const double GiB = 1024d * 1024 * 1024;

    /// <summary>
    /// The tile: a row a drive with its used and free space, its change over the kept day and a bar on one scale, the
    /// largest drive's size wide. A drive not read has no bar and says so; before the first snapshot every row says the
    /// card's waiting words.
    /// </summary>
    /// <param name="inputs">The kept buckets, for the change over the day.</param>
    /// <param name="drives">The drives' readings, "/" first.</param>
    /// <param name="waiting">The card's waiting words before the first snapshot; null once one has landed.</param>
    public static CloudSizeTile Tile(ResourceCardInputs inputs, IReadOnlyList<BoxDriveReading> drives, string? waiting)
    {
        var read = drives.Where(drive => drive is { Read: true, SizeB: > 0, UsedB: not null }).ToList();
        double top = read.Count == 0 ? 0 : read.Max(drive => (double)drive.SizeB!.Value);
        string total = waiting ?? read.Count switch
        {
            0 => "not reported yet",
            _ when read.Count == drives.Count => $"{Tib(read.Sum(drive => (double)drive.UsedB!.Value))} of {Tib(read.Sum(drive => (double)drive.SizeB!.Value))} TiB in all",
            _ => $"{Tib(read.Sum(drive => (double)drive.UsedB!.Value))} of {Tib(read.Sum(drive => (double)drive.SizeB!.Value))} TiB, {string.Join(" and ", read.Select(drive => drive.Short))} only",
        };
        var rows = drives.Select(drive => read.Contains(drive)
            ? new CloudSizeRow(drive.Key, drive.Label, Words(inputs, drive), drive.Percent, Math.Round(100 * drive.SizeB!.Value / top, 1))
            : new CloudSizeRow(drive.Key, drive.Label, waiting ?? "not reported yet", null, null));
        return new CloudSizeTile("disk-sizes", Title, total, top > 0 ? $"one scale, {Tib(top)} TiB wide" : "", [.. rows], Source);
    }

    /// <summary>"1.2 of 2.7 TiB used · 1.4 TiB free · up 166 GiB in 24 h": used of size, free, and the day's change when kept.</summary>
    /// <param name="inputs">The kept buckets.</param>
    /// <param name="drive">A drive the box reported.</param>
    public static string Words(ResourceCardInputs inputs, BoxDriveReading drive)
    {
        string free = drive.FreeB is { } bytes ? $" · {Tib(bytes)} TiB free" : "";
        return $"{BoxDrives.UsedOfSize(drive)} used{free}{Change(inputs, drive)}";
    }

    /// <summary>
    /// The newest kept share less the oldest in the last 24 hours of kept buckets (the ones the percent tile draws), times
    /// the size, in GiB: " · up 166 GiB in 24 h", or "in the last 9 h" when the drive's kept history is shorter than 23
    /// hours; empty with fewer than two kept buckets.
    /// </summary>
    /// <param name="inputs">The kept buckets.</param>
    /// <param name="drive">A drive the box reported.</param>
    public static string Change(ResourceCardInputs inputs, BoxDriveReading drive)
    {
        string reading = BoxDisks.Reading(drive);
        var kept = inputs.Month.Where(bucket => bucket.At >= inputs.Now - BoxDisks.Day && bucket.Means.GetValueOrDefault(reading) is not null).OrderBy(bucket => bucket.At).ToList();
        if (kept.Count < 2 || drive.SizeB is not { } size)
        {
            return "";
        }
        double gib = (kept[^1].Means[reading]!.Value - kept[0].Means[reading]!.Value) / 100 * size / GiB;
        double hours = (kept[^1].At - kept[0].At).TotalHours;
        string span = hours >= 23 ? "in 24 h" : string.Create(CultureInfo.InvariantCulture, $"in the last {Math.Max(1, Math.Round(hours)):0} h");
        return string.Create(CultureInfo.InvariantCulture, $" · {(gib < 0 ? "down" : "up")} {Math.Abs(gib):N0} GiB {span}");
    }

    private static string Tib(double bytes) => (bytes / TiB).ToString("0.0", CultureInfo.InvariantCulture);
}
// #endregion box-sizes
