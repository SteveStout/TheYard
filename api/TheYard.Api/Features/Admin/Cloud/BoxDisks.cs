// The box's disks at the front of its card (ADR: The box reports itself, the addendum on the disks at the front): a dial
// for each drive above the processor and the memory, a day of each drive's share among the live panels, each drive's history,
// and what the rail's title names. Every one is drawn from the drive's one reading (BoxDrives), so a dial, its tile line, its
// row and the rail cannot say two things about the same snapshot.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-disks
/// <summary>The box's disk dials, its day tile, its histories and the rail's title, from the drives' readings.</summary>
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
        string Figure(BoxDriveReading drive) => drive.Percent is { } p ? string.Create(CultureInfo.InvariantCulture, $"{p:0.0} %") : "not reported";
        string NotDrawn(BoxDriveReading drive) => $"{drive.Short} not drawn: {drive.Words.Replace("Not read: ", "", StringComparison.Ordinal)}";
        string figures = string.Join(" · ", drives.Select(drive => $"{drive.Short} {Figure(drive)}"));
        string legend = string.Join(" · ", read.Select(drive => drive.Label))
            + string.Concat(drives.Where(drive => !drive.Read).Select(drive => $" · {NotDrawn(drive)}"));
        return new CloudDayTile("disks", TileTitle, figures,
            [.. read.Select(drive => new CloudSpark(drive.Label, [.. day.Select(bucket => bucket.Means.GetValueOrDefault(Reading(drive)))]))],
            "24 h", legend, TileSource)
        {
            Drives = [.. drives.Select(drive => new CloudDayDrive(drive.Key, drive.Short, drive.Label, Figure(drive), drive.Read ? null : NotDrawn(drive)))],
        };
    }

    /// <summary>
    /// What the rail's line says when pointed at, every figure read: "WickedAwsome: processor 81 %; disks: / 42 % of 2.7 TiB,
    /// media drive 9 % of 18.2 TiB". The line itself prints the processor's figure, as on every card that declares none.
    /// </summary>
    /// <param name="processor">The processor dial's big figure.</param>
    /// <param name="drives">The drives' readings.</param>
    public static string RailTitle(string processor, IReadOnlyList<BoxDriveReading> drives) =>
        $"{BoxCard.Title}: processor {processor}; disks: {string.Join(", ", drives.Select(drive => drive.Read ? $"{drive.Short} {Big(drive)} of {drive.SizeTib}" : $"{drive.Short} not read"))}";

    /// <summary>
    /// A drive's history over the card's window, a panel of its own in the chart under the GPUs: each bucket's mean with its
    /// peak shaded, 0 % at the floor, no line (history only) and no rolls. The media drive's starts the day agent 6 reports;
    /// before that its panel says so.
    /// </summary>
    /// <param name="inputs">The window's kept buckets.</param>
    /// <param name="drive">The drive's reading.</param>
    public static CloudSeries History(ResourceCardInputs inputs, BoxDriveReading drive) =>
        ResourceView.Series(inputs, Reading(drive), $"disk {drive.Label} space used") with
        {
            Hook = $"disk-chart-{drive.Key}",
            Marks = false,
            Drive = drive.Key,
            Empty = drive.Key == "media" ? $"history starts when agent {BoxDrives.MediaAgent} reports" : "history starts with the box's first snapshot",
        };

    /// <summary>The kept reading a drive's history is under.</summary>
    /// <param name="drive">The drive's reading.</param>
    public static string Reading(BoxDriveReading drive) => drive.Key == "root" ? BoxDrives.RootReading : BoxDrives.MediaReading;
}
// #endregion box-disks
