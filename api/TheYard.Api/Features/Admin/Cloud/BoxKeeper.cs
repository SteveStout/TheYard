// The box's root file system graded on the space keeper's own lines (ADR-102, the addendum "a red is earned", on the
// box's disk): the keeper (spacekeeper.service) does nothing at its low line of free space or more and clears safe space
// to its high line below it, so a level that sits inside its normal band is the keeper doing its job, not a reason to
// act. Red only when the keeper has written SPACE-LOW or is not running with "/" under its low line; amber when "/" has
// stayed under the low line for a day of kept minutes; the lines are the keeper's, carried in the box's snapshot.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The space keeper's grade of "/", its words and its action.</summary>
public static class BoxKeeper
{
    /// <summary>The kept reading of the free space the keeper counts on "/", in GB of 1e9 bytes.</summary>
    public const string FreeReading = "root_free_gb";

    /// <summary>"/"'s tone from the keeper's facts: good when there are none, so the file system lines grade it instead.</summary>
    /// <param name="keeper">The keeper's facts in the snapshot; null from an agent before version 5.</param>
    /// <param name="lowADay">True when "/" has stayed under the low line for a day of kept minutes.</param>
    public static string Tone(BoxSpaceKeeper? keeper, bool lowADay) =>
        keeper is null ? "good"
        : keeper.SpaceLow || (keeper.UnitState != "active" && keeper.FreeB / 1e9 < keeper.LowGb) ? "alarm"
        : lowADay ? "warning"
        : "good";

    /// <summary>The keeper's state in words, with "/"'s free space and its lines; or that it is not read.</summary>
    /// <param name="keeper">The keeper's facts in the snapshot.</param>
    public static string Words(BoxSpaceKeeper? keeper) => keeper is null
        ? "the space keeper's state is not read (an agent before version 5), so / is graded on the file system lines"
        : string.Create(CultureInfo.InvariantCulture, $"/ has {keeper.FreeB / 1e9:N0} GB free · the space keeper clears it on its own below {keeper.LowGb:0} GB, to {keeper.HighGb:0} GB, and pauses work under {keeper.StopGb:0} GB only with nothing safe left · spacekeeper.service {keeper.UnitState}{(keeper.SpaceLow ? " · SPACE-LOW is written" : "")} · needs Steve only at SPACE-LOW");

    /// <summary>What a warning or an alarm on "/" asks for, and of whom; null when "/" needs nobody.</summary>
    /// <param name="keeper">The keeper's facts in the snapshot.</param>
    /// <param name="lowADay">True when "/" has stayed under the low line for a day of kept minutes.</param>
    public static string? Action(BoxSpaceKeeper? keeper, bool lowADay) => Tone(keeper, lowADay) switch
    {
        "alarm" when keeper!.SpaceLow => "Needs Steve: SPACE-LOW is written: the keeper found nothing safe to clear; its line in ~/media-work names what would free space",
        "alarm" => "Needs Steve: spacekeeper.service is not running with / under its low line: systemctl --user restart spacekeeper.service",
        "warning" => "Needs nobody: the space keeper is clearing; worth a look at what it waits on, its line in ~/media-work",
        _ => null,
    };

    /// <summary>
    /// True when every five-minute bucket of the last day kept the free space under the keeper's low line, and the kept
    /// buckets reach back the whole day: a gap of kept minutes is not a day under the line.
    /// </summary>
    /// <param name="month">The card's thirty days of five-minute buckets.</param>
    /// <param name="now">The card's clock.</param>
    /// <param name="keeper">The keeper's facts in the newest snapshot; null means no low line to hold.</param>
    public static bool LowADay(IReadOnlyList<ResourceBucket> month, DateTimeOffset now, BoxSpaceKeeper? keeper)
    {
        if (keeper is null)
        {
            return false;
        }
        var day = month.Where(bucket => bucket.At >= now.AddDays(-1) && bucket.Peaks.GetValueOrDefault(FreeReading) is not null).ToList();
        return day.Count > 0 && day.Min(bucket => bucket.At) <= now.AddDays(-1).AddMinutes(10) && day.All(bucket => bucket.Peaks[FreeReading] < keeper.LowGb);
    }
}
