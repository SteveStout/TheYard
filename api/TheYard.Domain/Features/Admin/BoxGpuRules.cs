// How the box's two GPUs are named and judged (ADR: The box reports itself, the addendum on the GPUs). nvidia-smi's index
// order is not stable on this box, so a card is named by its UUID and the role it has there; the cap is the limit the
// driver enforces now, never the factory limit or the highest cap it accepts; a reading over two minutes old is stale
// and never reads fine; the GPUs row's temperature lines are the box's own, the caps crawl's limit and the guard's trip,
// and a card's dial runs to the maker's limit for the card, the driver's slowdown mark when its name has none. Pure:
// the reading and the clock go in, the name and the level come out.
namespace TheYard.Domain.Features.Admin;

// #region box-gpu-rules
/// <summary>What a GPU on the box is called and how its reading is judged.</summary>
public static class BoxGpuRules
{
    /// <summary>The hot card: the bottom slot, factory limit 245 W, the one the upscaling leans on and the guard watches.</summary>
    public static readonly BoxGpuRole Hot = new("GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91", "hot", "hot (bottom)");

    /// <summary>The steady card: the top slot, factory limit 215 W, the one that drives the desktop and Sunshine.</summary>
    public static readonly BoxGpuRole Steady = new("GPU-c4c738be-b518-0d74-66d4-73ac84e906e9", "steady", "steady (top)");

    /// <summary>Both roles, hot first, the order the card lists them in.</summary>
    public static IReadOnlyList<BoxGpuRole> Roles { get; } = [Hot, Steady];

    /// <summary>How old a card's reading may be before it is stale: past it the row is amber and says so, never fine.</summary>
    public static readonly TimeSpan Stale = TimeSpan.FromMinutes(2);

    /// <summary>The GPUs row's temperature lines: amber at 75 °C, the caps crawl's own limit, red at 80 °C, where the guard trips. A card's dial reads its own limit instead (<see cref="MaxOf"/>).</summary>
    public static readonly (double Amber, double Red) Temperature = (75, 80);

    /// <summary>
    /// The maker's maximum temperature for a card, by its name: 88 °C for an RTX 2080, which nvidia-smi -q on the box
    /// states as "GPU Max Operating Temp: 88 C" and NVIDIA's own compare page as its Maximum GPU Temperature
    /// (https://www.nvidia.com/en-us/geforce/graphics-cards/compare/?section=compare-20); null for any other card.
    /// </summary>
    /// <param name="name">The card's name as nvidia-smi gives it.</param>
    public static double? Limit(string? name) =>
        name is not null && name.Contains("RTX 2080", StringComparison.OrdinalIgnoreCase) ? Rtx2080Limit : null;

    /// <summary>An RTX 2080's maximum temperature in °C, the figure <see cref="Limit"/> gives for one.</summary>
    public const double Rtx2080Limit = 88;

    /// <summary>A card's max on its dial, its panel and the temperatures row: the maker's limit, else the driver's own slowdown mark, else null.</summary>
    /// <param name="gpu">The card.</param>
    public static double? MaxOf(BoxGpu gpu) => Limit(gpu.Name) ?? gpu.SlowdownTemp;

    /// <summary>The card's memory lines, as a share of its own memory: amber at 85 %, red at 95 %.</summary>
    public static readonly (double Amber, double Red) Memory = (85, 95);

    /// <summary>The role a UUID has on this box, or null for a card it does not know.</summary>
    /// <param name="uuid">The card's UUID as nvidia-smi gives it.</param>
    public static BoxGpuRole? RoleOf(string? uuid) =>
        Roles.FirstOrDefault(role => string.Equals(role.Uuid, uuid, StringComparison.OrdinalIgnoreCase));

    /// <summary>The card's name on the page: its role, or "GPU" and its index for a card with no known UUID.</summary>
    /// <param name="uuid">The card's UUID; null from an agent that did not send it.</param>
    /// <param name="index">nvidia-smi's index, a detail only.</param>
    public static string Label(string? uuid, int index) => RoleOf(uuid)?.Label ?? $"GPU {index}";

    /// <summary>The key a card's line and kept reading go under: its role, or "gpu" and its index.</summary>
    /// <param name="uuid">The card's UUID.</param>
    /// <param name="index">nvidia-smi's index.</param>
    public static string Key(string? uuid, int index) => RoleOf(uuid)?.Key ?? $"gpu{index}";

    /// <summary>Whether a reading is stale: never timed (an agent before version 3), or older than <see cref="Stale"/>.</summary>
    /// <param name="readAt">When the card was read.</param>
    /// <param name="now">This process's clock.</param>
    public static bool IsStale(DateTimeOffset? readAt, DateTimeOffset now) => readAt is not { } at || now - at > Stale;

    /// <summary>The card's memory in use as a share of its own, 0 when it reports none.</summary>
    /// <param name="gpu">The card.</param>
    public static double MemoryShare(BoxGpu gpu) => gpu.MemTotalB > 0 ? 100.0 * gpu.MemUsedB / gpu.MemTotalB : 0;

    /// <summary>
    /// The card's level: red at 80 °C or 95 % of its memory, amber at 75 °C or 85 %, and amber when the reading is
    /// stale, so a reading nobody can vouch for never reads fine. A stale reading that is red still reads red.
    /// </summary>
    /// <param name="gpu">The card.</param>
    /// <param name="now">This process's clock.</param>
    public static BoxGpuLevel Level(BoxGpu gpu, DateTimeOffset now)
    {
        double memory = MemoryShare(gpu);
        return gpu.Temp >= Temperature.Red || memory >= Memory.Red ? BoxGpuLevel.Red
            : gpu.Temp >= Temperature.Amber || memory >= Memory.Amber || IsStale(gpu.ReadAt, now) ? BoxGpuLevel.Amber
            : BoxGpuLevel.Fine;
    }

    /// <summary>Where a card sits in the page's order: hot, then steady, then any card the box does not know.</summary>
    /// <param name="uuid">The card's UUID.</param>
    public static int Rank(string? uuid) => RoleOf(uuid) == Hot ? 0 : RoleOf(uuid) == Steady ? 1 : 2;

    /// <summary>The cards in the order the page lists them: hot, steady, then any other by index.</summary>
    /// <param name="gpus">The cards as the agent sent them.</param>
    public static IReadOnlyList<BoxGpu> Ordered(IEnumerable<BoxGpu> gpus) => [.. gpus.OrderBy(gpu => Rank(gpu.Uuid)).ThenBy(gpu => gpu.Index)];
}

/// <summary>A card's role on the box.</summary>
/// <param name="Uuid">The UUID that names it.</param>
/// <param name="Key">Its key: hot or steady.</param>
/// <param name="Label">Its name on the page, with its slot: "hot (bottom)".</param>
public sealed record BoxGpuRole(string Uuid, string Key, string Label);

/// <summary>How a card's reading is judged.</summary>
public enum BoxGpuLevel
{
    /// <summary>Fresh, and under every line.</summary>
    Fine,

    /// <summary>At an amber line, or stale.</summary>
    Amber,

    /// <summary>At a red line.</summary>
    Red,
}
// #endregion box-gpu-rules
