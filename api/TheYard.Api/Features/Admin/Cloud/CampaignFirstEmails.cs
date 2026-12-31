// The campaign card's first emails against the cap (ADR-118, the addendum on first emails against the cap): the cap
// counts first emails only, and cold follow-ups go outside it, so the ring is today's first emails over the cap of ten and
// the cold follow-ups are a sentence under it. The split is the Function's own count (its health route's sent_days, kept a
// minute as first_today and followups_today while it adds up to today's total); before it is read the ring shows no
// share at all, never the whole day's count over a cap that did not count it. Cold mail that goes every day reads a
// listed no-email day as any other day.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>Today's sends inside and outside the cap, as the card's dial, row, chart and readout print them.</summary>
public static class CampaignFirstEmails
{
    /// <summary>What the dial says while the Function's split is not read.</summary>
    public static readonly string NotSplit = $"First emails and cold follow-ups are counted apart by the Function; its answer is read within the hour. Cold follow-ups are outside the cap of {CampaignCard.DailyCap}.";

    /// <summary>The day's whole count and its split from the newest kept minute; the split is null while it is not read or does not add up.</summary>
    /// <param name="inputs">The kept minutes.</param>
    public static (double? Sent, (int First, int FollowUps)? Split) Today(ResourceCardInputs inputs)
    {
        var minute = inputs.LastHour.LastOrDefault(m => m.Values.GetValueOrDefault("sent_today") is not null);
        if (minute is null)
        {
            return (null, null);
        }
        double sent = minute.Values["sent_today"]!.Value;
        return minute.Values.GetValueOrDefault("first_today") is { } first && minute.Values.GetValueOrDefault("followups_today") is { } follow && first + follow == sent
            ? (sent, ((int)first, (int)follow))
            : (sent, null);
    }

    /// <summary>
    /// The left dial: in shadow, the day's written emails against the cap as before; on, the first emails over the cap with
    /// the cold follow-ups in a sentence under it, or, before the split is read, the day's whole count with no share and no mark.
    /// </summary>
    /// <param name="shadow">True when the switch is not on.</param>
    /// <param name="written">The day's written count in shadow.</param>
    /// <param name="sent">The day's whole count.</param>
    /// <param name="split">Today's first emails and cold follow-ups, or null.</param>
    public static CloudDial Dial(bool shadow, double? written, double? sent, (int First, int FollowUps)? split)
    {
        string cap = $"cap {CampaignCard.DailyCap}";
        if (shadow)
        {
            return new CloudDial("Written today, in shadow", ResourceView.Share(written, CampaignCard.DailyCap), written is { } n ? $"{ResourceView.Number(n)} of {CampaignCard.DailyCap}" : ResourceView.Number(written),
                "the daily cap", 100, null, null, null, written is null ? "info" : "good")
            { AmberText = cap };
        }
        if (sent is null)
        {
            return new CloudDial("First emails today", null, "not read", "the daily cap", 100, null, null, null, "info") { AmberText = cap };
        }
        if (split is not { } known)
        {
            return new CloudDial("First emails today", null, $"{ResourceView.Number(sent)} sent", "split not read yet", null, null, null, null, "good", NotSplit);
        }
        int all = known.First + known.FollowUps;
        string evidence = known.FollowUps switch
        {
            0 => "No cold follow-ups went today; they are outside the cap.",
            1 => $"1 cold follow-up also went today, outside the cap. {all} emails in all.",
            _ => $"{known.FollowUps} cold follow-ups also went today, outside the cap. {all} emails in all.",
        };
        return new CloudDial("First emails today", ResourceView.Share(known.First, CampaignCard.DailyCap), $"{known.First} of {CampaignCard.DailyCap}", "the daily cap", 100, null, null, null, "good", evidence) { AmberText = cap };
    }

    /// <summary>Whether cold mail goes every day: COLDFOLLOWUP on and COLD_EVERY_DAY true, both as the Function's health route read them; false when either is off or not read.</summary>
    /// <param name="inputs">The kept hours.</param>
    public static bool ColdEveryDay(ResourceCardInputs inputs) =>
        ResourceView.Fact(inputs, "cold_followup", "") == "on" && ResourceView.Fact(inputs, "cold_every_day", "") == "true";

    /// <summary>The route's days as (day, first emails, cold follow-ups); empty while the route has not said.</summary>
    /// <param name="fact">"yyyy-MM-dd,capped,outside;...", or null.</param>
    public static IReadOnlyDictionary<DateOnly, (int First, int FollowUps)> Days(string? fact) =>
        (fact ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(row => row.Split(','))
            .Where(c => c.Length == 3 && DateOnly.TryParseExact(c[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .GroupBy(c => DateOnly.ParseExact(c[0], "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToDictionary(g => g.Key, g => (Count(g.First()[1]), Count(g.First()[2])));

    /// <summary>
    /// Emails a day for thirty days against the cap, the replies marked: each day's first emails from the route's split,
    /// cold follow-ups not drawn, or, before the split is read, each day's whole count, named so.
    /// </summary>
    /// <param name="days">The card schema's days.</param>
    /// <param name="split">The route's split by day, empty when not read.</param>
    /// <param name="today">The Central day.</param>
    public static CloudChart Chart(IReadOnlyList<(DateOnly Day, int Sent, int Shadow, int Bounced, int Replies)> days, IReadOnlyDictionary<DateOnly, (int First, int FollowUps)>? split, DateOnly today)
    {
        var window = Enumerable.Range(0, 30).Select(i => today.AddDays(i - 29)).ToList();
        long Ms(DateOnly day) => new DateTimeOffset(day.ToDateTime(new TimeOnly(13, 0)), TimeSpan.Zero).ToUnixTimeMilliseconds();
        var byDay = days.ToDictionary(d => d.Day);
        bool apart = split is { Count: > 0 };
        double Of(int count) => 100.0 * count / CampaignCard.DailyCap;
        var sent = window.Select(d => new CloudPoint(Ms(d), apart ? (split!.TryGetValue(d, out var s) ? Of(s.First) : 0) : byDay.TryGetValue(d, out var r) ? Of(r.Sent) : 0)).ToList();
        var written = window.Select(d => new CloudPoint(Ms(d), byDay.TryGetValue(d, out var r) ? Of(r.Shadow) : 0)).ToList();
        var marks = window.Where(d => byDay.TryGetValue(d, out var r) && r.Replies > 0).Select(d => new CloudMark(Ms(d), "count", $"{byDay[d].Replies} replies to the {d:ddd d MMM} emails")).ToList();
        string legend = apart
            ? "teal first emails · green written in shadow · red the daily cap of ten first emails; cold follow-ups are outside the cap and are not drawn"
            : "teal every email sent, cold follow-ups included · green written in shadow · red the daily cap of ten first emails";
        return new CloudChart("Emails a day, last 30 days", [new(apart ? "First emails" : "Sent", sent) { Red = 100 }, new("Written in shadow", written) { Red = 100 }], marks, 100,
            legend + " · each red mark is a day whose emails drew replies; weekends count like weekdays (Steve's ruling, seven days a week)",
            Ms(window[0]));
    }

    private static int Count(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : 0;
}
