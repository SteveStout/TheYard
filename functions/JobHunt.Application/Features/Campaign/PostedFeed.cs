using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The posted leads (RULE 25 as amended for the campaign's decision makers): a decision maker named for a posted role with no application
/// behind it yet is emailed on Day 2 of the campaign, with the "I saw" first line (Templates P-v1 and P-v2). Each pass reads
/// nightly/posted-contacts-&lt;date&gt;.tsv for the last seven Central days and writes one Track A lead a person with no
/// AppliedAt, CreatedBy "posted/" and the lane ("posted/&lt;lane&gt;/email" when the browser was down and the email goes
/// with no Day 0). One person a company by email in thirty days: the engineering leader the leaders lane named first, else the
/// poster, and an HR or talent leader only when nobody else was named (ADR-118, the addendum on the fit line);
/// any other person there is skipped as "one person a company by email", and a company that already has a Track A or
/// posted lead in the thirty days is left alone, so a lead TrackAFeed has since given its AppliedAt is never written back
/// to none. It never sends.
/// </summary>
public sealed partial class PostedFeed(IMergeStore store, ITrackABook book, IMxCheck mx, TimeProvider time)
{
    /// <summary>The days a company has one person by email.</summary>
    public const int CompanyDays = 30;

    /// <summary>The run every posted lead's CreatedBy starts with.</summary>
    public const string Run = "posted";

    /// <summary>The skip for a second person at a company.</summary>
    public const string OnePerson = "one person a company by email";

    /// <summary>The feed's log, one line a pass.</summary>
    public const string Log = "campaign/posted.log";

    /// <summary>The CreatedBy for a posted row: "posted/" and its lane, and "/email" when the email goes with no Day 0.</summary>
    public static string RunFor(string? lane, bool emailFirst) =>
        Run + "/" + (string.IsNullOrWhiteSpace(lane) ? "unnamed" : lane.Trim()) + (emailFirst ? "/" + PostedContacts.Email : string.Empty);

    /// <summary>Whether a lead's CreatedBy names a posted row.</summary>
    public static bool IsPosted(string? createdBy) => createdBy is not null && createdBy.StartsWith(Run + "/", StringComparison.Ordinal);

    /// <summary>The lane a posted lead's CreatedBy names, or null for any other lead.</summary>
    public static string? Lane(string? createdBy) => IsPosted(createdBy) ? createdBy![(Run.Length + 1)..].Split('/')[0] : null;

    /// <summary>Whether a posted lead's email goes with no Day 0 on LinkedIn.</summary>
    public static bool EmailFirst(string? createdBy) => IsPosted(createdBy) && createdBy!.EndsWith("/" + PostedContacts.Email, StringComparison.Ordinal);

    /// <summary>
    /// Whether a title is an HR or talent leader's (Head of Talent, VP of People, an HR Director): the backup, given a row only
    /// when nobody else was named for the company and role (ADR-118, the addendum on the fit line; RULE 73's leader one level above stays first).
    /// </summary>
    public static bool IsTalent(string? title) => title is not null && Talent().IsMatch(title);

    /// <summary>Whether a posted lead's person was named by the leaders lane (the leader, or the HR or talent leader as its backup).</summary>
    public static bool IsLeader(string? createdBy) => Lane(createdBy) is { } lane && TrackAFeed.RunFor(lane) != TrackAFeed.Run;

    /// <summary>The hold for a posted lead whose Day 2 is not due yet.</summary>
    public const string NotDue = "posted Day 2 not due";

    /// <summary>The hold for a posted lead while POSTED_SEND is off.</summary>
    public const string SwitchOff = "posted send off";

    /// <summary>
    /// A posted lead's Day 2 (RULE 25 as amended 12/5, Day 0 on LinkedIn, Day 2 by email): due when the person's verified
    /// Day 0 row on the tracker (an invite seen on the sent page, or an InMail sent) is two or more Central days old; when
    /// the row names no LinkedIn touch because the browser was down ("posted/&lt;lane&gt;/email"); or when three days
    /// have passed since the lead was written with LinkedIn still queued. Answers the Day 0 for the send order, or the hold.
    /// </summary>
    public static (DateOnly? DayZero, string? Hold) DayTwo(LeadRecord lead, IReadOnlyList<string[]> master, DateOnly today)
    {
        var written = DateOnly.FromDateTime(CentralClock.Local(lead.CreatedAt));
        DateOnly? touched = null;
        foreach (var row in master)
        {
            if (OwnDayZero(row, lead) && Day(row[4]) is { } day && (touched is null || day < touched))
            {
                touched = day;
            }
        }
        if (touched is { } zero)
        {
            return today.DayNumber - zero.DayNumber >= 2 ? (zero, null) : (null, $"{NotDue}: Day 0 {zero:yyyy-MM-dd}");
        }
        if (EmailFirst(lead.CreatedBy))
        {
            return (written, null);
        }
        return today.DayNumber - written.DayNumber >= 3 ? (written, null) : (null, $"{NotDue}: LinkedIn queued since {written:yyyy-MM-dd}");
    }

    /// <summary>
    /// Whether a tracker row is this lead's own verified Day 0: its person, its company, an invite or InMail verified. The
    /// live-thread rule leaves that row out for a posted lead, because the Day 2 email is the sequence's next touch, not a
    /// cold email over somebody else's conversation (RULE 25 as amended 12/5).
    /// </summary>
    public static bool OwnDayZero(string[] row, LeadRecord lead) =>
        row.Length >= 7 && ApplicationCap.Same(row[1], lead.ContactName) && ApplicationCap.Same(row[2], lead.CompanyName) && DayZeroTouch(row[6]);

    /// <summary>Whether a tracker row's notes are a verified Day 0: an invite seen on the sent page, or an InMail sent.</summary>
    public static bool DayZeroTouch(string notes)
    {
        string opening = notes.TrimStart()[..Math.Min(TrackerRows.OpeningLength, notes.TrimStart().Length)];
        if (notes.Contains("UNVERIFIED", StringComparison.Ordinal) || NotASend().IsMatch(opening))
        {
            return false;
        }
        return notes.Contains("Verified on the sent page", StringComparison.Ordinal) || InMailSent().IsMatch(opening);
    }

    /// <summary>Runs one pass and answers its line: counts only.</summary>
    public async Task<string> RunAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        var rows = new List<PostedContact>();
        int unread = 0;
        for (int back = TrackAFeed.WindowDays - 1; back >= 0; back--)
        {
            string path = PostedContacts.File(today.AddDays(-back));
            if (await store.ExistsAsync(path, ct))
            {
                var (read, missed) = PostedContacts.Parse(TrackerCsvText.Decode(await store.ReadAsync(path, ct)));
                rows.AddRange(read);
                unread += missed;
            }
        }
        var known = (await book.PostedKeysAsync(now.AddDays(-CompanyDays), ct)).ToHashSet(StringComparer.Ordinal);
        int written = 0, already = 0, second = 0;
        foreach (var company in rows.GroupBy(r => r.Contact.CompanyKey, StringComparer.Ordinal))
        {
            var people = company.GroupBy(r => r.Contact.ContactName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            var chosen = people.OrderBy(p => IsTalent(p.Contact.ContactTitle) ? 2 : IsLeader(RunFor(p.Contact.Lane, false)) ? 0 : 1).First();
            second += people.Count - 1;
            if (!known.Add(company.Key))
            {
                already++;
                continue;
            }
            var contact = chosen.Contact;
            int companyId = await book.CompanyIdAsync(new SpoolCompany(contact.CompanyKey, null, [contact.Company], "Unknown", null, null, null, null, []), Run, now, ct);
            bool named = contact.ContactEmail is { } address && !TrackAFeed.IsGeneralMailbox(address) && CompanyKey.Of(address) == contact.CompanyKey
                && contact.EmailSource?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true;
            bool? hasMx = named ? await mx.HasMxAsync(contact.CompanyKey, ct) : null;
            var lead = new SpoolLead
            {
                CompanyKey = contact.CompanyKey, Track = "A", Company = contact.Company, RoleTitle = contact.RoleTitle, PostingUrl = contact.PostingUrl,
                WhatTheyDo = "", FirstName = contact.FirstName, ContactName = contact.ContactName, ContactTitle = contact.ContactTitle,
                ContactEmail = named ? contact.ContactEmail : null, EmailSource = named ? contact.EmailSource : null,
                AppliedAt = null, AppliedCount = null, ProofKey = contact.ProofKey, RefCode = contact.RefCode, Links = contact.Links,
                AskFor1 = contact.AskFor1, AskFor2 = contact.AskFor2,
            };
            var inputs = new StrengthInputs(RemoteStance.Unknown, 0, true, null, null, chosen.FirstSeen ?? today, null);
            await book.SaveLeadAsync(companyId, lead, hasMx, Strength.Score(inputs, today), Strength.Hash(inputs), RunFor(contact.Lane, chosen.EmailFirst), now, ct);
            written++;
        }
        string line = string.Create(CultureInfo.InvariantCulture,
            $"posted: {rows.Count} named in {TrackAFeed.WindowDays} days ({unread} unread), {written} rows written, {already} companies already had one in {CompanyDays} days, {second} skipped: {OnePerson}");
        await store.EnsureFolderAsync("campaign", ct);
        await store.AppendAsync(Log, TrackerCsvText.Encode($"{CentralClock.Local(now):yyyy-MM-dd HH:mm:ss} {line}\r\n"), ct);
        return line;
    }

    /// <summary>Where POSTED_SEND=shadow writes the posted leads' would-sends, one file a Central day.</summary>
    public const string ShadowFolder = "campaign/shadow";

    /// <summary>
    /// Writes the day's posted would-sends, in send order, each with its address, template and whole text, to
    /// campaign/shadow/&lt;day&gt;.md (a later pass that day rewrites it), and answers its part of the pass line.
    /// </summary>
    public static async Task<string> ShadowAsync(IMergeStore store, DateOnly day, IReadOnlyList<(LeadRecord Lead, RenderedEmail Email)> emails, CancellationToken ct)
    {
        var text = new System.Text.StringBuilder(string.Create(CultureInfo.InvariantCulture, $"# Posted would-sends, {day:yyyy-MM-dd} (POSTED_SEND=shadow, nothing sent)\n"));
        foreach (var (lead, email) in emails)
        {
            var template = CampaignTemplate.For(lead);
            text.Append(CultureInfo.InvariantCulture, $"\n## {lead.CompanyName}: {lead.ContactName}, {lead.ContactTitle}\n- To: {lead.ContactEmail}\n- Template: {template.Id} {template.Version} ({lead.CreatedBy})\n- Subject: {email.Subject}\n\n{email.Text}");
        }
        string path = $"{ShadowFolder}/{day:yyyy-MM-dd}.md";
        await store.EnsureFolderAsync(ShadowFolder, ct);
        await store.WriteAsync(path, TrackerCsvText.Encode(text.ToString()), ct);
        return string.Create(CultureInfo.InvariantCulture, $" | posted shadow: {emails.Count} would-send in {path}");
    }

    [GeneratedRegex(@"\b(talent|people|human resources|HR|recruit(ing|er|ment)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Talent();

    [GeneratedRegex(@"\b(DRAFT(ED)?|NOT SENT|SHADOW|DRY)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotASend();

    [GeneratedRegex(@"^\s*INMAIL SENT\b", RegexOptions.IgnoreCase)]
    private static partial Regex InMailSent();

    private static DateOnly? Day(string text) =>
        DateOnly.TryParseExact(text.Trim(), ["M/d/yyyy", "yyyy-MM-dd", "MM/dd/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}
