// The box's temperatures on dials and in the chart (ADR: The box reports itself, the addendum "the temperatures on dials
// and in the chart"): the processor's package sensor and each GPU by its role, each read once from the newest snapshot
// in degrees, and drawn as a dial under the processor and the memory and as a panel of the chart after the GPUs' loads.
// The processor's lines are its sensor's own high mark and ten degrees under it, never typed; a GPU's are the guard's
// (BoxGpuRules.Temperature). A dial's colour is held fifteen minutes on the kept minutes, and its thirty-day high is the
// month's peak, or the reading now when that is higher. Before a reading, each part says what it waits for.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-temps
/// <summary>One temperature, as its dial and its chart panel both print it.</summary>
/// <param name="Key">"cpu", "gpu-hot" or "gpu-steady", which the page's hooks are named for.</param>
/// <param name="Name">The dial's name: "CPU temperature".</param>
/// <param name="Series">The chart panel's name: "CPU temperature", "GPU hot (bottom) temperature".</param>
/// <param name="Kept">The kept reading its history and its held colour are read from.</param>
/// <param name="Now">The reading now in °C, from the newest snapshot; null when it is not read.</param>
/// <param name="Lines">Amber and max in °C; null when nothing gives them (no snapshot yet, or a processor sensor with no high mark).</param>
/// <param name="Words">The sentence under the dial: where its lines come from, or why it is not read.</param>
/// <param name="Source">Where it is read, printed with the dial.</param>
/// <param name="Shade">The series colour its panel wears, its part's load colour ("first", "third", "fourth").</param>
/// <param name="Empty">What its panel says while nothing is read in the window.</param>
public sealed record BoxTempReading(string Key, string Name, string Series, string Kept, double? Now, (double Amber, double Red)? Lines, string Words, string Source, string Shade, string Empty);

/// <summary>The box's three temperatures: read once, then a dial and a chart series each.</summary>
public static class BoxTemps
{
    /// <summary>The kept reading of the processor's package sensor.</summary>
    public const string CpuReading = "temp_cpu";

    /// <summary>The kept reading of the hot card's temperature, by its UUID.</summary>
    public const string HotReading = "temp_gpu_hot";

    /// <summary>The kept reading of the steady card's temperature, by its UUID.</summary>
    public const string SteadyReading = "temp_gpu_steady";

    /// <summary>The unit a temperature dial and panel are drawn in, on 0 to 100 of it.</summary>
    public const string Unit = "°C";

    /// <summary>Where the processor's dial is read.</summary>
    public const string CpuSource = "/sys/class/hwmon, the package sensor and its own high mark, in the box's snapshot";

    /// <summary>Where a GPU's dial is read.</summary>
    public const string GpuSource = "nvidia-smi --query-gpu, in the box's snapshot";

    /// <summary>The sentence under the processor's dial while it is not lit.</summary>
    public const string CpuWhy = "Amber and max come from the sensor's own high mark.";

    /// <summary>The sentence under a GPU's dial while it is not lit.</summary>
    public const string GpuWhy = "Max is where the GPU guard trips.";

    /// <summary>The three temperatures, the processor's first, then the hot card's and the steady card's; a card's staleness judged on this process's clock.</summary>
    /// <param name="snapshot">The newest snapshot, or null before the first since this process started.</param>
    /// <param name="now">This process's clock.</param>
    public static IReadOnlyList<BoxTempReading> Read(BoxSnapshot? snapshot, DateTimeOffset now) =>
        [Cpu(snapshot), Gpu(snapshot, BoxGpuRules.Hot, now), Gpu(snapshot, BoxGpuRules.Steady, now)];

    /// <summary>The processor's package sensor: red at its own high mark and amber ten degrees under it, no marks when it has none.</summary>
    /// <param name="snapshot">The newest snapshot, or null.</param>
    public static BoxTempReading Cpu(BoxSnapshot? snapshot)
    {
        var package = snapshot is null ? null : BoxSource.Package(snapshot);
        (double Amber, double Red)? lines = package?.High is { } high ? (high - CloudThresholds.BoxTemperatureUnder, high) : null;
        string words = snapshot is null ? $"Not read: {BoxSource.Waiting}" : package is null ? "Not read: no sensor read" : CpuWhy;
        return new("cpu", "CPU temperature", "CPU temperature", CpuReading, package?.Now, lines, words, CpuSource, "first", "history starts with the box's first snapshot");
    }

    /// <summary>A card found by its role's UUID, on the guard's lines, 75 and 80; not read when the snapshot has no such card or its reading is stale.</summary>
    /// <param name="snapshot">The newest snapshot, or null.</param>
    /// <param name="role">The card's role.</param>
    /// <param name="now">This process's clock, which staleness is judged on as the GPU row judges it.</param>
    public static BoxTempReading Gpu(BoxSnapshot? snapshot, BoxGpuRole role, DateTimeOffset now)
    {
        var card = snapshot?.Gpus.FirstOrDefault(gpu => BoxGpuRules.RoleOf(gpu.Uuid) == role);
        bool stale = card is not null && BoxGpuRules.IsStale(card.ReadAt, now);
        string words = snapshot is null ? $"Not read: {BoxSource.Waiting}"
            : card is null ? "Not read: no GPU read"
            : stale ? $"Not read: the card's newest reading is over {BoxGpuRules.Stale.TotalMinutes:0} min old"
            : GpuWhy;
        bool hot = role == BoxGpuRules.Hot;
        return new(hot ? "gpu-hot" : "gpu-steady", hot ? "Hot GPU (bottom)" : "Steady GPU (top)", hot ? "GPU hot (bottom) temperature" : "GPU steady (top) temperature",
            hot ? HotReading : SteadyReading, card is null || stale ? null : card.Temp, BoxGpuRules.Temperature, words, GpuSource, hot ? "third" : "fourth", "history starts with the next kept minute");
    }

    /// <summary>
    /// A temperature's dial in degrees: the reading now, its lines, its thirty-day high (the month's peak, or now when that is
    /// higher or nothing is kept) as the line in the ring and the dot, its held tone and its sentence.
    /// </summary>
    /// <param name="inputs">The kept minutes, for the high and the held tone.</param>
    /// <param name="temp">The temperature.</param>
    public static CloudDial Dial(ResourceCardInputs inputs, BoxTempReading temp)
    {
        var (_, peak) = ResourceFolding.Spread(inputs.Month, temp.Kept);
        double? high = temp.Now is { } now && (peak is null || now > peak) ? now : peak;
        string absolute = high is { } h ? $"30-day high {h.ToString("0", CultureInfo.InvariantCulture)}°" : "not reported yet";
        return new CloudDial(temp.Name, temp.Now, BoxWords.Degrees(temp.Now), absolute, temp.Lines?.Amber, temp.Lines?.Red, null, high, Tone(inputs, temp), temp.Words)
        {
            Key = temp.Key,
            Source = temp.Source,
            Unit = Unit,
        };
    }

    /// <summary>
    /// The dial's tone, held fifteen minutes like every minute dial: information with no reading, or while fewer than fifteen
    /// kept minutes carry it (the first minutes after a release); else the shared dial rule over the reading now and its
    /// kept hour. A reading with no lines is never lit.
    /// </summary>
    /// <param name="inputs">The kept minutes.</param>
    /// <param name="temp">The temperature.</param>
    public static string Tone(ResourceCardInputs inputs, BoxTempReading temp)
    {
        if (temp.Now is null)
        {
            return "info";
        }
        var lines = temp.Lines ?? (double.PositiveInfinity, double.PositiveInfinity);
        var held = ResourceView.Tone(ResourceView.Hour(inputs, temp.Kept), lines, hourly: false);
        return held == PlanTone.Info ? "info" : CloudTones.Dial(temp.Now, lines, held);
    }

    /// <summary>
    /// A temperature's history over the card's window, a panel of its own after the GPUs' loads: in degrees on 0 to 100, its
    /// dial's lines, its part's colour, no rolls and no events, and what it says while nothing is read.
    /// </summary>
    /// <param name="inputs">The window's kept buckets.</param>
    /// <param name="temp">The temperature.</param>
    public static CloudSeries History(ResourceCardInputs inputs, BoxTempReading temp) =>
        ResourceView.Series(inputs, temp.Kept, temp.Series, lines: temp.Lines is { } lines ? (lines.Amber, lines.Red) : null) with
        {
            Hook = $"temp-chart-{temp.Key}",
            Marks = false,
            Unit = Unit,
            Shade = temp.Shade,
            Empty = temp.Empty,
        };
}
// #endregion box-temps
