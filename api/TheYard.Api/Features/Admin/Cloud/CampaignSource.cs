// What the campaign card reads (ADR-118, Decision 6): the campaign database's card schema, counts only, once a
// minute for today's figures and once an hour for the days, the leads and the Sunday table; the campaign's
// switch from the Function's health route, the same read the nightly card makes, and from the same answer whether
// today is a no-email day and the next send's day (the mail gate's own reading of its file), the cold follow-up switches
// and each day's sends inside and outside the cap. When today's total differs from the split the route last gave, the
// route is read again, at most once every five minutes, so the split follows the 8 AM send within minutes. Nothing here
// opens a file on the share, and nothing here can read a name: the site's database user may select from the card schema alone.
using System.Globalization;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The campaign card's reads.</summary>
/// <param name="counts">The card schema's reader.</param>
/// <param name="health">The Function's health route, read once an hour for the switch and the no-email day; null when it did not answer.</param>
/// <param name="resource">The campaign database's resource id and tenant, for the header's portal link; null when the directory does not hold it.</param>
/// <param name="database">The campaign's database, by its name in configuration (Azure:Resources:CampaignDatabase).</param>
public sealed class CampaignSource(ICampaignCounts counts, Func<CancellationToken, Task<FunctionHealth?>> health, Func<CancellationToken, Task<(string Id, string? Tenant)?>> resource, string database)
{
    /// <summary>The campaign's database, its name on the bill.</summary>
    public string Database => database;

    /// <summary>The readings kept a minute: today's sent, written, bounced and answered, and today's sends inside and outside the cap.</summary>
    public static readonly IReadOnlyList<string> Readings = ["sent_today", "written_today", "bounced_today", "replies_today", "first_today", "followups_today"];

    /// <summary>How long after a read of the route another may be made for the split to catch up with today's total.</summary>
    public static readonly TimeSpan SplitAgain = TimeSpan.FromMinutes(5);

    private Split? _split;

    /// <summary>The minute: today's four counts, or none when the database did not answer.</summary>
    /// <param name="from">Unused: the counts are today's, read whole.</param>
    /// <param name="to">The minute.</param>
    /// <param name="version">The site's version, kept with the minute.</param>
    /// <param name="cancellation">Stops the read.</param>
    public async Task<IReadOnlyList<ResourceMinute>> MinutesAsync(DateTimeOffset from, DateTimeOffset to, string version, CancellationToken cancellation)
    {
        var read = await counts.ReadAsync(cancellation);
        if (!read.Read)
        {
            return [];
        }
        var today = Today(read, to);
        int sent = today?.Sent ?? 0;
        var day = DateOnly.FromDateTime(TheYard.Domain.Features.Admin.NightlySlots.Local(to));
        var split = _split is { } held ? SplitOf(held.SentDays, day) : null;
        if (split is not { } known || known.Capped + known.Outside != sent)
        {
            if (_split is null || to - _split.At >= SplitAgain)
            {
                var answer = await health(cancellation);
                _split = new Split(answer?.SentDays, to);
                split = SplitOf(answer?.SentDays, day);
            }
        }
        bool agrees = split is { } found && found.Capped + found.Outside == sent;
        return [new ResourceMinute(to, new Dictionary<string, double?>
        {
            ["sent_today"] = sent,
            ["written_today"] = today?.Shadow ?? 0,
            ["bounced_today"] = today?.Bounced ?? 0,
            ["replies_today"] = today?.Replies ?? 0,
            // Today's split only while it adds up to today's total: the minutes after the send read no split, never a stale one.
            ["first_today"] = agrees ? split!.Value.Capped : null,
            ["followups_today"] = agrees ? split!.Value.Outside : null,
        }, version)];
    }

    /// <summary>A day's sends inside and outside the cap from the route's sent_days fact; a day the fact does not list sent none, and no fact is no split.</summary>
    /// <param name="fact">"yyyy-MM-dd,capped,outside;...", or null.</param>
    /// <param name="day">The Central day.</param>
    public static (int Capped, int Outside)? SplitOf(string? fact, DateOnly day)
    {
        if (fact is null)
        {
            return null;
        }
        string key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var row = fact.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(r => r.Split(',')).FirstOrDefault(c => c.Length == 3 && c[0] == key);
        return row is null ? (0, 0)
            : int.TryParse(row[1], NumberStyles.None, CultureInfo.InvariantCulture, out int capped) && int.TryParse(row[2], NumberStyles.None, CultureInfo.InvariantCulture, out int outside) ? (capped, outside)
            : null;
    }

    /// <summary>The hour: the days, the leads, the Sunday table, the switch and the no-email day, each a fact; a read that fails is the card's note.</summary>
    /// <param name="hour">The hour.</param>
    /// <param name="since">Unused: the campaign has no Activity Log events of its own.</param>
    /// <param name="cancellation">Stops the read.</param>
    public async Task<ResourceHour> HourAsync(DateTimeOffset hour, DateTimeOffset since, CancellationToken cancellation)
    {
        var read = await counts.ReadAsync(cancellation);
        var facts = new Dictionary<string, string?>(StringComparer.Ordinal);
        var (id, tenant) = await resource(cancellation) ?? ("", null);
        if (!read.Read)
        {
            facts[ResourceView.MissingFact] = read.Note;
            return new ResourceHour(hour, id, tenant, facts, []);
        }
        facts["days"] = string.Join(';', read.Days.Select(d => string.Join(',', d.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), d.Sent, d.Shadow, d.Bounced, d.Replies)));
        if (read.Leads is { } leads)
        {
            foreach (var (key, value) in new (string, int)[]
            {
                ("open", leads.Open), ("with_address", leads.WithAddress), ("waiting_address", leads.WaitingOnAddress), ("blocked", leads.Blocked),
                ("no_mx", leads.NoMx), ("unverified", leads.Unverified), ("companies", leads.Companies), ("stopped", leads.Stopped), ("boards", leads.Boards),
            })
            {
                facts[key] = value.ToString(CultureInfo.InvariantCulture);
            }
            facts["last_scan"] = leads.LastScanAt?.ToString("o", CultureInfo.InvariantCulture);
            facts["first_written"] = leads.FirstWrittenAt?.ToString("o", CultureInfo.InvariantCulture);
            facts["first_sent"] = leads.FirstSentAt?.ToString("o", CultureInfo.InvariantCulture);
            facts["last_bounce"] = leads.LastBounceAt?.ToString("o", CultureInfo.InvariantCulture);
        }
        facts["weeks"] = CloudTable.ToFact(read.Weeks
            .OrderBy(w => w.Template, StringComparer.Ordinal).ThenBy(w => w.Track, StringComparer.Ordinal).ThenBy(w => w.ProofKey, StringComparer.Ordinal).ThenBy(w => w.Weekday, StringComparer.Ordinal)
            .Select(w => new[] { $"{w.Template}, track {w.Track}", w.Weekday, w.ProofKey, $"{w.Replies} of {w.Sent} ({CampaignCard.Rate(w.Replies, w.Sent)})" }));
        var answer = await health(cancellation);
        var switches = answer?.Switches;
        facts["database"] = database;
        facts["switch"] = switches?.GetValueOrDefault("EMAIL_CAMPAIGN") ?? (switches is null ? null : "off");
        // A health route that did not answer leaves both null, and the card reads a silent morning as it always has.
        facts["no_email_today"] = answer?.NoEmailToday;
        facts["next_email_day"] = answer?.NextEmailDay;
        // The split's switches and days; an older Function that does not say leaves them null, and the card reads its whole count.
        facts["cold_followup"] = answer?.ColdFollowUp;
        facts["cold_every_day"] = answer?.ColdEveryDay;
        facts["sent_days"] = answer?.SentDays;
        if (answer is not null)
        {
            _split = new Split(answer.SentDays, hour);
        }
        return new ResourceHour(hour, id, tenant, facts, []);
    }

    /// <summary>The route's newest sent_days and when it was read.</summary>
    private sealed record Split(string? SentDays, DateTimeOffset At);

    private static CampaignDay? Today(CampaignCountsRead read, DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(TheYard.Domain.Features.Admin.NightlySlots.Local(at));
        return read.Days.FirstOrDefault(d => d.Day == day);
    }
}
