// The box's disks at the front of its card (ADR: The box reports itself, the addendum on the disks at the front): a dial
// for each drive above the processor and the memory, a day of each drive's share among the live panels, and the two
// figures the rail prints. Every one is drawn from the drive's one reading (BoxDrives), so a dial, its tile line, its
// row and the rail cannot say two things about the same snapshot.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-disks
/// <summary>The box's disk dials, its day tile and its rail figures, from the drives' readings.</summary>
public static class BoxDisks
{
    /// <summary>The day tile's title.</summary>
    public const string TileTitle = "Disks, live, the last 24 hours";

    /// <summary>Where the day tile is read.</summary>
    public const string TileSource = "kept minutes: disk_root and disk_media, from the box's snapshot each minute";

    /// <summary>How far back the day tile reaches.</summary>
    public static readonly TimeSpan Day = TimeSpan.FromHours(24);

    /// <summary>The drive's dial: its share used, its used of its size, its own lines, its thirty-day peak and its words.</summary>
    /// <param name="inputs">The kept minutes, for the peak.</param>
    /// <param name="drive">The drive's one reading.</param>
    public static CloudDial Dial(ResourceCardInputs inputs, BoxDriveReading drive)
    {
        var (_, peak) = ResourceFolding.Spread(inputs.Month, Reading(drive));
        return new CloudDial(drive.Name, drive.Percent, Big(drive), BoxDrives.UsedOfSize(drive), drive.Amber, drive.Red, null, drive.Read ? peak : null, drive.Tone, drive.Words)
        {
            Key = drive.Key,
            Low = drive.Low,
            Source = drive.Key == "root"
                ? "df and the space keeper's own lines, in the box's snapshot"
                : $"df's line for {drive.Mount}, in the box's snapshot (agent {BoxDrives.MediaAgent})",
        };
    }

    /// <summary>The dial's big figure, and the rail's: a whole percent, or "not read".</summary>
    /// <param name="drive">The drive's reading.</param>
    public static string Big(BoxDriveReading drive) =>
        drive.Percent is { } percent ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(percent, MidpointRounding.AwayFromZero):0} %") : "not read";

    /// <summary>
    /// The day tile: each drive's share over the last day of kept five-minute buckets, the figures from the drives'
    /// readings (the same as their dials, to one place). A drive not reported has no line, and the legend says why.
    /// </summary>
    /// <param name="inputs">The kept minutes.</param>
    /// <param name="drives">The drives' readings, "/" first.</param>
    public static CloudDayTile Tile(ResourceCardInputs inputs, IReadOnlyList<BoxDriveReading> drives)
    {
        var day = inputs.Month.Where(bucket => bucket.At >= inputs.Now - Day).OrderBy(bucket => bucket.At).ToList();
        var read = drives.Where(drive => drive.Read).ToList();
        string figures = string.Join(" · ", drives.Select(drive => $"{Short(drive)} {(drive.Percent is { } p ? string.Create(CultureInfo.InvariantCulture, $"{p:0.0} %") : "not reported")}"));
        string legend = string.Join(" · ", read.Select(Legend))
            + string.Concat(drives.Where(drive => !drive.Read).Select(drive => $" · {Short(drive)} not drawn: {drive.Words.Replace("Not read: ", "", StringComparison.Ordinal)}"));
        return new CloudDayTile("disks", TileTitle, figures,
            [.. read.Select(drive => new CloudSpark(Legend(drive), [.. day.Select(bucket => bucket.Means.GetValueOrDefault(Reading(drive)))]))],
            "24 h", legend, TileSource);
    }

    /// <summary>The rail's figures, "/" then the media drive, each its dial's big figure; a drive not read is left out.</summary>
    /// <param name="drives">The drives' readings.</param>
    public static IReadOnlyList<string> RailFigures(IReadOnlyList<BoxDriveReading> drives) => [.. drives.Where(drive => drive.Read).Select(Big)];

    /// <summary>What the rail's line says when pointed at: "WickedAwsome disks: / 37 %, media drive 8 %".</summary>
    /// <param name="drives">The drives' readings.</param>
    public static string RailTitle(IReadOnlyList<BoxDriveReading> drives) =>
        $"{BoxCard.Title} disks: {string.Join(", ", drives.Select(drive => $"{Short(drive)} {Big(drive)}"))}";

    /// <summary>
    /// A drive's history over the card's window, a panel of its own in the chart under the GPUs: each bucket's mean with its
    /// peak shaded, 0 % at the floor, no line (history only) and no rolls. The media drive's starts the day agent 6 reports;
    /// before that its panel says so.
    /// </summary>
    /// <param name="inputs">The window's kept buckets.</param>
    /// <param name="drive">The drive's reading.</param>
    public static CloudSeries History(ResourceCardInputs inputs, BoxDriveReading drive) =>
        ResourceView.Series(inputs, Reading(drive), $"disk {Legend(drive)} space used") with
        {
            Hook = $"disk-chart-{drive.Key}",
            Marks = false,
            Colour = HistoryColour,
            Empty = drive.Key == "media" ? $"history starts when agent {BoxDrives.MediaAgent} reports" : "history starts with the box's first snapshot",
        };

    /// <summary>The chart colour both drives' histories are drawn in, the third, as the approved mock draws them.</summary>
    public const int HistoryColour = 2;

    /// <summary>The kept reading a drive's history is under.</summary>
    /// <param name="drive">The drive's reading.</param>
    public static string Reading(BoxDriveReading drive) => drive.Key == "root" ? BoxDrives.RootReading : BoxDrives.MediaReading;

    /// <summary>A drive's name in a figure: "/" or "media drive".</summary>
    private static string Short(BoxDriveReading drive) => drive.Key == "root" ? "/" : "media drive";

    /// <summary>A drive's line in the legend: "/ (SSD array)" or "media drive (20 TB)".</summary>
    private static string Legend(BoxDriveReading drive)
    {
        string[] name = drive.Name.Split(", ", 2);
        return name.Length < 2 ? Short(drive) : $"{Short(drive)} ({name[1]})";
    }
}
// #endregion box-disks
