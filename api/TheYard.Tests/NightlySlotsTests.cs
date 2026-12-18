
namespace TheYard.Tests;

/// <summary>
/// The nightly lane's slot table (ADR: The Nightly Function on the Admin tab): which Central hour
/// is which run, on an ordinary day and on both daylight-saving days; the slots due in a window and
/// the next one; how a month of five-minute firing counts is judged on time, late or missed; and
/// the Function's clock held to the same file, so the card and the Function read one table.
/// </summary>
public sealed class NightlySlotsTests
{
    private static DateTimeOffset At(string utc) => DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture);

    // #region nightly-slot-tests
    /// <summary>
    /// A day on Central daylight time, five hours behind UTC: every slot hour, the three records hours that were dropped
    /// (8 AM, 4 PM and 8 PM, NightlySlots.DroppedBookkeepingHours), and three hours that never were slots.
    /// </summary>
    [Theory]
    [InlineData("2026-10-20T05:00:00Z", "bookkeeping")]
    [InlineData("2026-10-20T09:00:00Z", "nightly")]
    [InlineData("2026-10-20T13:00:00Z", null)]
    [InlineData("2026-10-20T17:00:00Z", "bookkeeping")]
    [InlineData("2026-10-20T21:00:00Z", null)]
    [InlineData("2026-10-21T01:00:00Z", null)]
    [InlineData("2026-10-20T08:00:00Z", null)]
    [InlineData("2026-10-20T10:00:00Z", null)]
    [InlineData("2026-10-20T18:00:00Z", null)]
    public void Each_central_hour_is_its_slot_or_none(string utc, string? slot) =>
        Assert.Equal(slot, NightlySlots.Slot(At(utc)));

    /// <summary>
    /// The two days the offset moves: in November the 4 AM slot is an hour later in UTC than the
    /// day before, and in March an hour earlier; the hour that repeats or vanishes is never a slot.
    /// </summary>
    [Theory]
    [InlineData("2026-11-01T05:00:00Z", "bookkeeping")]
    [InlineData("2026-11-01T06:00:00Z", null)]
    [InlineData("2026-11-01T07:00:00Z", null)]
    [InlineData("2026-11-01T09:00:00Z", null)]
    [InlineData("2026-11-01T10:00:00Z", "nightly")]
    [InlineData("2026-03-08T09:00:00Z", "nightly")]
    [InlineData("2026-03-08T10:00:00Z", null)]
    public void The_slots_follow_central_time_across_daylight_saving(string utc, string? slot) =>
        Assert.Equal(slot, NightlySlots.Slot(At(utc)));

    [Fact]
    public void A_day_holds_three_slots_one_of_them_the_reply_lane_and_a_part_hour_start_is_not_counted()
    {
        var day = NightlySlots.Due(At("2026-10-20T00:00:00Z"), At("2026-10-21T00:00:00Z"));
        Assert.Equal(3, day.Count);
        Assert.Equal(new[] { At("2026-10-20T05:00:00Z"), At("2026-10-20T17:00:00Z") }, day.Where(d => d.Slot == NightlySlots.Bookkeeping).Select(d => d.At));
        Assert.Equal(new[] { At("2026-10-20T09:00:00Z") }, day.Where(d => d.Slot == NightlySlots.Reply).Select(d => d.At));
        Assert.True(day.SequenceEqual(day.OrderBy(d => d.At)), "the slots come oldest first");
        var fromHalfPast = NightlySlots.Due(At("2026-10-20T05:30:00Z"), At("2026-10-20T13:00:00Z"));
        Assert.Equal(new[] { At("2026-10-20T09:00:00Z") }, fromHalfPast.Select(d => d.At));
        Assert.Empty(NightlySlots.Due(At("2026-10-20T09:00:00Z"), At("2026-10-20T09:00:00Z")));
    }

    [Fact]
    public void The_next_slot_is_strictly_after_the_moment_asked()
    {
        Assert.Equal((At("2026-10-20T09:00:00Z"), NightlySlots.Reply), NightlySlots.Next(At("2026-10-20T08:59:00Z")));
        Assert.Equal((At("2026-10-20T17:00:00Z"), NightlySlots.Bookkeeping), NightlySlots.Next(At("2026-10-20T09:00:00Z")));
        Assert.Equal((At("2026-10-21T05:00:00Z"), NightlySlots.Bookkeeping), NightlySlots.Next(At("2026-10-20T17:00:00Z")));
        Assert.Equal(At("2026-11-01T10:00:00Z"), NightlySlots.Next(At("2026-11-01T05:00:00Z")).At);
    }

    [Fact]
    public void A_slot_is_on_time_in_its_first_five_minutes_late_later_in_its_hour_and_missed_otherwise()
    {
        var due = NightlySlots.Due(At("2026-10-20T09:00:00Z"), At("2026-10-21T06:00:00Z"));
        (DateTimeOffset, double)[] executions =
        [
            (At("2026-10-20T08:55:00Z"), 1),
            (At("2026-10-20T09:00:00Z"), 1),
            (At("2026-10-20T17:00:00Z"), 0),
            (At("2026-10-20T17:20:00Z"), 2),
            (At("2026-10-21T06:00:00Z"), 1),
        ];
        var tally = NightlySlots.Tally(due, executions);
        Assert.Equal(new SlotTally(3, 1, 1, 1), tally);
        Assert.Equal(33.3, tally.OnTimePercent);
        Assert.Equal((NightlySlots.Late, (DateTimeOffset?)At("2026-10-20T17:20:00Z")), NightlySlots.Judge(At("2026-10-20T17:00:00Z"), executions));
        Assert.Equal((NightlySlots.Missed, (DateTimeOffset?)null), NightlySlots.Judge(At("2026-10-21T05:00:00Z"), executions));
        Assert.Null(NightlySlots.Tally([], executions).OnTimePercent);
    }

    [Fact]
    public void The_central_day_starts_at_central_midnight()
    {
        Assert.Equal(At("2026-10-20T05:00:00Z"), NightlySlots.StartOfCentralDay(At("2026-10-20T23:00:00Z")));
        Assert.Equal(At("2026-11-02T06:00:00Z"), NightlySlots.StartOfCentralDay(At("2026-11-02T12:00:00Z")));
    }

    /// <summary>
    /// The Function's own clock, compiled into this project, answers every hour of both
    /// daylight-saving days exactly as the table does: the same slot, the same 4 AM, the same
    /// Central hour. The Function compiles the table by a link in its project, held below too.
    /// </summary>
    [Theory]
    [InlineData("2026-03-08")]
    [InlineData("2026-11-01")]
    [InlineData("2026-10-21")]
    public void The_function_s_clock_answers_every_hour_of_a_daylight_saving_day_as_the_table_does(string day)
    {
        var start = DateTimeOffset.Parse(day + "T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        int fourAms = 0;
        for (var hour = start; hour < start.AddDays(1); hour = hour.AddHours(1))
        {
            Assert.Equal(NightlySlots.Slot(hour), JobHunt.Domain.Shared.Clock.CentralClock.Slot(hour));
            Assert.Equal(NightlySlots.Local(hour), JobHunt.Domain.Shared.Clock.CentralClock.Local(hour));
            Assert.Equal(NightlySlots.Slot(hour) == NightlySlots.Reply, JobHunt.Domain.Shared.Clock.CentralClock.IsFourAm(hour));
            fourAms += JobHunt.Domain.Shared.Clock.CentralClock.IsFourAm(hour) ? 1 : 0;
        }
        // One 4 AM in each UTC day read: 09:00Z under daylight time, 10:00Z under standard time.
        Assert.Equal(1, fourAms);
        Assert.Equal((NightlySlots.Reply, NightlySlots.Bookkeeping), (JobHunt.Domain.Shared.Clock.CentralClock.Reply, JobHunt.Domain.Shared.Clock.CentralClock.Bookkeeping));
        string project = File.ReadAllText(Path.Combine(Repo.Root(), "functions", "JobHunt.Domain", "JobHunt.Domain.csproj"));
        Assert.Contains("<Compile Include=\"..\\..\\api\\TheYard.Domain\\Features\\Admin\\NightlySlots.cs\" Link=\"NightlySlots.cs\" />", project, StringComparison.Ordinal);
    }
    // #endregion nightly-slot-tests

    /// <summary>
    /// The records run keeps midnight and noon only; the three hours it gave up are one named set, so putting them back
    /// is one word: the set emptied, or its hours moved into the kept set.
    /// </summary>
    [Fact]
    public void The_records_run_keeps_midnight_and_noon_and_names_the_hours_it_dropped()
    {
        Assert.Equal(new[] { 0, 12 }, NightlySlots.BookkeepingHours.Order());
        Assert.Equal(new[] { 8, 16, 20 }, NightlySlots.DroppedBookkeepingHours.Order());
        Assert.Empty(NightlySlots.BookkeepingHours.Intersect(NightlySlots.DroppedBookkeepingHours));
        Assert.Equal("midnight and noon", NightlySlots.BookkeepingWords);
        Assert.All(Enumerable.Range(0, 6).Select(i => i * 4), h => Assert.True(NightlySlots.BookkeepingHours.Contains(h) || NightlySlots.DroppedBookkeepingHours.Contains(h) || h == 4));
    }

    /// <summary>The grace's edge, by the second: a firing at 4:59 past the slot is on time, at 5:00 it is late.</summary>
    [Theory]
    [InlineData("2026-10-20T09:04:59Z", "on time")]
    [InlineData("2026-10-20T09:05:00Z", "late")]
    public void The_grace_ends_at_five_minutes_exactly(string fired, string outcome)
    {
        var judged = NightlySlots.Judge(At("2026-10-20T09:00:00Z"), [(At(fired), 1)]);
        Assert.Equal(outcome == "on time" ? NightlySlots.OnTime : NightlySlots.Late, judged.Outcome);
    }
}
