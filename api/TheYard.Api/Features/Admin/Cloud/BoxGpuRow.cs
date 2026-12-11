// The box's GPU row (ADR: The box reports itself, the addendum on the GPUs): each card by its role, read by UUID with
// the index a detail; its load and its encoder's; its memory and temperature against the box's own lines; its draw
// against the cap the driver enforces now, with the card's factory limit and the highest cap the driver accepts beside
// it, small; and when the cards were read, in seconds while the reading is fresh. A reading over two minutes old, or one
// an agent before version 3 never timed, says stale and never reads fine.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-gpu-row
/// <summary>The row "What are the GPUs doing?".</summary>
public static class BoxGpuRow
{
    /// <summary>The row's question.</summary>
    public const string Question = "What are the GPUs doing?";

    /// <summary>The row for the newest snapshot, judged on this process's clock.</summary>
    /// <param name="snapshot">The newest snapshot.</param>
    /// <param name="now">This process's clock.</param>
    public static CloudRow Row(BoxSnapshot snapshot, DateTimeOffset now)
    {
        var cards = BoxGpuRules.Ordered(snapshot.Gpus);
        var (hotAmber, hotRed) = BoxGpuRules.Temperature;
        var (memoryAmber, memoryRed) = BoxGpuRules.Memory;
        string tone = BoxRows.Worst(cards.Select(gpu => Tone(BoxGpuRules.Level(gpu, now))));
        string rule = $"amber at {hotAmber:0} °C or {memoryAmber:0} % of a card's memory, red at {hotRed:0} °C (the guard's trip) or {memoryRed:0} %; "
            + $"amber and stale when the newest reading is over {BoxGpuRules.Stale.TotalMinutes:0} min old; power is the draw against the cap the driver enforces, the factory limit and the highest cap the driver accepts beside it";
        return new CloudRow("gpus", Question, cards.Count == 0 ? "no GPU read" : AsOf(cards, now), [new(rule, null)], tone)
        {
            Table = new CloudTable(["Card", "Load", "Encoder", "Memory", "Temp", "Power", "State"],
                [.. cards.Select(gpu => (IReadOnlyList<CloudLink>)[.. Cells(gpu).Select(cell => new CloudLink(cell, null))])]),
        };
    }

    /// <summary>
    /// When the cards were read: "as of 11:09:33, 119 s ago", from the older of the two, in whole seconds while fresh as the
    /// live panel says it; "stale, as of 11:09:33, 2 min ago" past the line; and for an agent before version 3, which read
    /// the cards once at its start and never said when, stale with the way out.
    /// </summary>
    public static string AsOf(IReadOnlyList<BoxGpu> cards, DateTimeOffset now)
    {
        if (cards.Any(gpu => gpu.ReadAt is null))
        {
            return "stale: the agent before version 3 read the cards once, at its start, and never said when; install the new agent";
        }
        var oldest = cards.Min(gpu => gpu.ReadAt!.Value);
        string asOf = $"as of {BoxWords.Clock(oldest)}, ";
        return BoxGpuRules.IsStale(oldest, now)
            ? $"stale, {asOf}{BoxWords.Span(now - oldest)} ago"
            : $"{asOf}{Math.Max(0, (int)(now - oldest).TotalSeconds)} s ago";
    }

    /// <summary>One card's cells: its name with the index as a detail, load, encoder, memory, temperature, power and state.</summary>
    public static IReadOnlyList<string> Cells(BoxGpu gpu) =>
    [
        $"{BoxGpuRules.Label(gpu.Uuid, gpu.Index)} · GPU {gpu.Index}",
        BoxWords.Percent(gpu.Load),
        BoxWords.Percent(gpu.EncoderLoad),
        $"{BoxWords.Bytes(gpu.MemUsedB)} of {BoxWords.Bytes(gpu.MemTotalB)}",
        BoxWords.Degrees(gpu.Temp),
        Power(gpu),
        gpu.Pstate,
    ];

    /// <summary>
    /// The draw against the enforced cap, then the card's factory limit and the highest cap the driver accepts, each only
    /// when the agent sent it: "188 W of 220 W cap · factory 245 W · max 300 W".
    /// </summary>
    public static string Power(BoxGpu gpu)
    {
        static string Watts(double? watts) => watts is { } value ? $"{value.ToString("0", CultureInfo.InvariantCulture)} W" : "?";
        if (gpu.PowerW is null)
        {
            return "not read";
        }
        string factory = gpu.PowerDefaultLimitW is null ? "" : $" · factory {Watts(gpu.PowerDefaultLimitW)}";
        string max = gpu.PowerMaxLimitW is null ? "" : $" · max {Watts(gpu.PowerMaxLimitW)}";
        return $"{Watts(gpu.PowerW)} of {Watts(gpu.PowerLimitW)} cap{factory}{max}";
    }

    /// <summary>A level as the card's tone.</summary>
    public static string Tone(BoxGpuLevel level) => level switch
    {
        BoxGpuLevel.Red => "alarm",
        BoxGpuLevel.Amber => "warning",
        _ => "good",
    };
}
// #endregion box-gpu-row
