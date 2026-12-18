// The nightly lane's slots in Central time, the one table both the Function that fires them and the
// Admin tab card that watches them read (ADR: The Nightly Function on the Admin tab). The Function's
// timer fires every hour on the hour in UTC, because Flex Consumption on Linux does not honour a
// time zone setting, and this decides what each hour is in America/Chicago: 4 AM is the reply lane,
// and midnight and noon are the records run (BookkeepingHours; the hours it gave up are
// DroppedBookkeepingHours). Pure: the moment goes in, the slot
// comes out; nothing here reads the clock. The Function compiles this same file by a link in its
// project, so the two can never keep different tables.
namespace TheYard.Domain.Features.Admin;

// #region nightly-slots
/// <summary>The nightly lane's slots in Central time, and how a month of firings is judged against them.</summary>
public static class NightlySlots
{
    /// <summary>The 4 AM reply lane, by the name its dispatch carries.</summary>
    public const string Reply = "nightly";

    /// <summary>The twice-daily records run, at <see cref="BookkeepingHours"/>, by the name its dispatch carries.</summary>
    public const string Bookkeeping = "bookkeeping";

    /// <summary>The Central hours the records run fires: midnight and noon.</summary>
    public static readonly IReadOnlySet<int> BookkeepingHours = new HashSet<int> { 0, 12 };

    /// <summary>
    /// The records hours given up, 8 AM, 4 PM and 8 PM, kept by name so they come back in a word: move them into
    /// <see cref="BookkeepingHours"/> (or empty this set and put them there) and the Function and the Admin card both
    /// follow, since both read this table. The reason and the day are in the changelog and the Nightly Function record.
    /// </summary>
    public static readonly IReadOnlySet<int> DroppedBookkeepingHours = new HashSet<int> { 8, 16, 20 };

    /// <summary>The records run's hours in words, in order ("midnight and noon"), for the cards that name them.</summary>
    public static string BookkeepingWords
    {
        get
        {
            string[] words = [.. BookkeepingHours.Order().Select(h => h switch
            {
                0 => "midnight",
                12 => "noon",
                < 12 => h.ToString(System.Globalization.CultureInfo.InvariantCulture) + " AM",
                _ => (h - 12).ToString(System.Globalization.CultureInfo.InvariantCulture) + " PM",
            })];
            return words.Length <= 1 ? string.Concat(words) : string.Join(", ", words[..^1]) + " and " + words[^1];
        }
    }

    /// <summary>The zone the slots are written in.</summary>
    public const string ZoneId = "America/Chicago";

    /// <summary>What an on-time slot, a late one and a missed one are called.</summary>
    public const string OnTime = "on time", Late = "late", Missed = "missed";

    /// <summary>How long after the hour a firing still counts as on time: the first five-minute bucket.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);

    private static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    /// <summary>The moment in Central wall-clock time.</summary>
    /// <param name="utc">The moment.</param>
    public static DateTime Local(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Central).DateTime;

    /// <summary>The run the hour of this moment starts, or null when the hour is not a slot.</summary>
    /// <param name="utc">The moment.</param>
    public static string? Slot(DateTimeOffset utc)
    {
        int hour = Local(utc).Hour;
        if (hour == 4)
        {
            return Reply;
        }
        return BookkeepingHours.Contains(hour) ? Bookkeeping : null;
    }

    /// <summary>
    /// Every whole UTC hour from <paramref name="from"/> (inclusive) to <paramref name="to"/>
    /// (exclusive) whose Central hour is a slot, oldest first, with the slot it is. Central's offset
    /// is always a whole number of hours, so a whole UTC hour is a whole Central hour.
    /// </summary>
    /// <param name="from">Where the window starts.</param>
    /// <param name="to">Where the window ends.</param>
    public static IReadOnlyList<(DateTimeOffset At, string Slot)> Due(DateTimeOffset from, DateTimeOffset to)
    {
        var due = new List<(DateTimeOffset At, string Slot)>();
        for (var hour = CeilingHour(from); hour < to; hour = hour.AddHours(1))
        {
            if (Slot(hour) is { } slot)
            {
                due.Add((hour, slot));
            }
        }
        return due;
    }

    /// <summary>The first slot hour strictly after <paramref name="after"/>, with the slot it is.</summary>
    /// <param name="after">The moment to look from.</param>
    public static (DateTimeOffset At, string Slot) Next(DateTimeOffset after)
    {
        // A slot comes at least twice a day, so this ends within a day.
        for (var hour = FloorHour(after).AddHours(1); ; hour = hour.AddHours(1))
        {
            string? slot = Slot(hour);
            if (slot is not null)
            {
                return (hour, slot);
            }
        }
    }

    /// <summary>
    /// What became of one slot: on time when a bucket that starts inside its first five minutes
    /// counted a firing; late when the first bucket that counted one starts later in the same hour;
    /// missed otherwise. The moment it fired comes back beside the word, null when it was missed.
    /// </summary>
    /// <param name="slot">The slot's hour, UTC.</param>
    /// <param name="executions">Buckets of firings: each bucket's start and how many it counted.</param>
    public static (string Outcome, DateTimeOffset? FiredAt) Judge(DateTimeOffset slot, IReadOnlyList<(DateTimeOffset At, double Count)> executions)
    {
        DateTimeOffset? first = null;
        foreach (var (at, count) in executions)
        {
            if (count > 0 && at >= slot && at < slot.AddHours(1) && (first is null || at < first))
            {
                first = at;
            }
        }
        if (first is not { } fired)
        {
            return (Missed, null);
        }
        return fired < slot + Grace ? (OnTime, fired) : (Late, fired);
    }

    /// <summary>How many of the due slots fired on time, late, or not at all.</summary>
    /// <param name="due">The slots that were due, from <see cref="Due"/>.</param>
    /// <param name="executions">Buckets of firings: each bucket's start and how many it counted.</param>
    public static SlotTally Tally(IReadOnlyList<(DateTimeOffset At, string Slot)> due, IReadOnlyList<(DateTimeOffset At, double Count)> executions)
    {
        int onTime = 0, late = 0, missed = 0;
        foreach (var (at, _) in due)
        {
            string outcome = Judge(at, executions).Outcome;
            if (outcome == OnTime)
            {
                onTime++;
            }
            else if (outcome == Late)
            {
                late++;
            }
            else
            {
                missed++;
            }
        }
        return new SlotTally(due.Count, onTime, late, missed);
    }

    /// <summary>The UTC moment the Central day holding <paramref name="utc"/> began; midnight is never skipped or repeated in Chicago.</summary>
    /// <param name="utc">The moment.</param>
    public static DateTimeOffset StartOfCentralDay(DateTimeOffset utc)
    {
        var midnight = Local(utc).Date;
        return new DateTimeOffset(midnight, Central.GetUtcOffset(midnight)).ToUniversalTime();
    }

    private static DateTimeOffset FloorHour(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
    }

    private static DateTimeOffset CeilingHour(DateTimeOffset at)
    {
        var floor = FloorHour(at);
        return floor == at.ToUniversalTime() ? floor : floor.AddHours(1);
    }
}

/// <summary>A month of slots, counted: how many were due, and how many fired on time, late or not at all.</summary>
/// <param name="Due">The slots that were due.</param>
/// <param name="OnTime">The ones that fired inside their first five minutes.</param>
/// <param name="Late">The ones that fired later in their hour.</param>
/// <param name="Missed">The ones that did not fire in their hour.</param>
public sealed record SlotTally(int Due, int OnTime, int Late, int Missed)
{
    /// <summary>
    /// The share on time, in per cent to one place; null when nothing was due. Counted in tenths of a per cent and rounded
    /// to a whole tenth, because a whole-number rounding is the same on every runtime where Math.Round(x, 1) is not
    /// (3 of 2000 is 0.2 on .NET 10 and 0.1 on .NET 11 that way), and this file is compiled into the Function too, which
    /// keeps it to itself (ADR: Moving to .NET 11 in four ships, G6).
    /// </summary>
    public double? OnTimePercent => Due == 0 ? null : Math.Round(1000.0 * OnTime / Due) / 10;
}
// #endregion nightly-slots
