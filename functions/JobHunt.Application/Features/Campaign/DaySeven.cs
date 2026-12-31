using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Application.Features.Campaign;

/// <summary>What a pass knows for the Day 7 follow-ups: FOLLOWUP_SEND, the pass's own log and every real send it read.</summary>
/// <param name="Mode">FOLLOWUP_SEND: off holds every follow-up, shadow writes it to campaign/shadow/ and never sends it, on sends it.</param>
/// <param name="Logged">The sends of the pass's own kind (real or shadow), for the 30-day rule.</param>
/// <param name="Real">Every real send of the window read, the first emails a follow-up answers.</param>
public sealed record FollowUps(CampaignMode Mode, IReadOnlyList<LoggedEmail> Logged, IReadOnlyList<LoggedEmail> Real)
{
    /// <summary>No follow-up context: every emailed lead is held as off.</summary>
    public static FollowUps None { get; } = new(CampaignMode.Off, [], []);

    /// <summary>COLDFOLLOWUP from the share switches: on, shadow or off; off keeps the Day 7 one-liner's rules as they were.</summary>
    public string Cold { get; init; } = "off";

    /// <summary>The proven blanks by person key (ColdFollowUp.Blanks).</summary>
    public IReadOnlyDictionary<string, ColdBlanks> Blanks { get; init; } = new Dictionary<string, ColdBlanks>(StringComparer.Ordinal);

    /// <summary>Draws a new link code none of the share's codes holds; null holds every cold follow-up.</summary>
    public Func<string>? Mint { get; init; }
}

/// <summary>
/// The Day 7 follow-up by email (RULE 25 as amended 12/5): Template F v1, Steve's wording, a reply in the first email's own
/// thread, "Re: " and its subject, to the address it went to. Due as <see cref="Sequence"/> answers from the person's verified
/// tracker rows and the real emails; held by <see cref="SecondTouch"/> otherwise. The company's 30 days leave out the person's
/// own first email (their Day 7 reply is part of it) and still hold a second person at the company, and the live-thread rule
/// leaves out the person's own rows (a reply from them has already ended the sequence) and still holds anyone else's.
/// </summary>
public static partial class DaySeven
{
    /// <summary>The templates whose first email named a role: A v2 to v9, P v1 to v8 (A v8, A v9, P v7 and P v8 name it with no "Remote").</summary>
    public static readonly IReadOnlySet<string> RoleTemplates = new HashSet<string>(StringComparer.Ordinal) { "A-v2", "A-v3", "P-v1", "P-v2", "A-v4", "A-v5", "P-v3", "P-v4", "A-v6", "A-v7", "P-v5", "P-v6", "A-v8", "A-v9", "P-v7", "P-v8" };

    /// <summary>The marker the 06:00 program ends a LinkedIn Day 7 follow-up's tracker row on: that touch is the follow-up.</summary>
    public const string LinkedInMark = "| SEQUENCE: day 7";

    /// <summary>The hold for a follow-up that is due while FOLLOWUP_SEND is off.</summary>
    public const string SwitchOff = "follow-up: FOLLOWUP_SEND is off";

    /// <summary>The hold for a rendered follow-up that carries a link: never sent.</summary>
    public const string HasLink = "follow-up: a link in the text";

    /// <summary>Where FOLLOWUP_SEND=shadow writes the day's would-sends.</summary>
    public static string ShadowPath(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"{PostedFeed.ShadowFolder}/followup-{day:yyyy-MM-dd}.md");

    /// <summary>The lead's first real email: the one to the person's own address first, else the earliest.</summary>
    public static LoggedEmail? First(LeadRecord lead, IReadOnlyList<LoggedEmail> real) =>
        real.Where(e => e.LeadId == lead.Id && !e.Shadow && e.Touch == 1)
            .OrderBy(e => TrackAFeed.IsGeneralMailbox(e.To) ? 1 : 0).ThenBy(e => e.CentralDay).ThenBy(e => e.SentAt).FirstOrDefault();

    /// <summary>Whether a tracker row is the lead's person's: their name and their company.</summary>
    public static bool Person(string[] row, LeadRecord lead) =>
        row.Length >= 7 && ApplicationCap.Same(row[1], lead.ContactName) && ApplicationCap.Same(row[2], lead.CompanyName);

    /// <summary>
    /// The lead as the tracker names its person, the family-name rule of the 06:00 messages (ReplyQueueTwo.Tracked) for a
    /// person read with no Count: when no row at the lead's company carries the lead's own name, and the rows there whose
    /// family name is the lead's and whose first name starts the lead's, or is started by it, name one person, the lead
    /// under that name. A posted contact the company's page calls "Mo" is "Mohamed" on every tracker row; read by the
    /// page's name he had no touches and never entered the sequence. Two such names are two people, and neither is taken.
    /// </summary>
    /// <param name="lead">The lead, or a posted contact read as one.</param>
    /// <param name="master">The tracker's rows.</param>
    public static LeadRecord Tracked(LeadRecord lead, IReadOnlyList<string[]> master)
    {
        var company = master.Where(row => row.Length >= 7 && ApplicationCap.Same(row[2], lead.CompanyName)).ToList();
        if (company.Any(row => ApplicationCap.Same(row[1], lead.ContactName)))
        {
            return lead;
        }
        var names = company.Where(row => Nickname(row[1], lead.ContactName)).Select(row => row[1].Trim()).DistinctBy(PersonName, StringComparer.Ordinal).ToList();
        return names.Count == 1 ? lead with { ContactName = names[0] } : lead;
    }

    /// <summary>Two names for one person: the same family name, and one first name, two letters or more, the start of the other.</summary>
    /// <param name="a">A Person cell.</param>
    /// <param name="b">Another.</param>
    public static bool Nickname(string a, string b)
    {
        string[] x = PersonName(a).Split(' ', StringSplitOptions.RemoveEmptyEntries), y = PersonName(b).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (x.Length < 2 || y.Length < 2 || x[^1] != y[^1])
        {
            return false;
        }
        var (shorter, longer) = x[0].Length <= y[0].Length ? (x[0], y[0]) : (y[0], x[0]);
        return shorter.Length >= 2 && longer.StartsWith(shorter, StringComparison.Ordinal);
    }

    /// <summary>A person's name as PersonGate.Name reads it on the box: nothing after a comma, no parenthesis, title or middle initial, lower case.</summary>
    private static string PersonName(string cell) =>
        Spaces().Replace(Initial().Replace(Title().Replace(Parenthesis().Replace((cell ?? string.Empty).Split(',')[0], string.Empty), string.Empty), " "), " ").Trim().ToLowerInvariant();

    /// <summary>What is known of the lead's person: verified LinkedIn rows and real emails as touches, their inbound rows, the first email.</summary>
    public static SequenceFacts Facts(LeadRecord lead, IReadOnlyList<LoggedEmail> real, IReadOnlyList<string[]> master)
    {
        var mine = real.Where(e => e.LeadId == lead.Id && !e.Shadow).ToList();
        var person = Tracked(lead, master);
        var rows = master.Where(row => Person(row, person)).ToList();
        var touches = rows.Where(LinkedInTouch).Select(row => (Row: row, Day: Day(row[4]))).Where(r => r.Day is not null)
            .Select(r => new SequenceStep(r.Day!.Value, Sequence.LinkedIn, r.Row[6].Contains(LinkedInMark, StringComparison.Ordinal)) { TrackerCount = Count(r.Row[0]) })
            .Concat(mine.Select(e => new SequenceStep(e.CentralDay, Sequence.Email, e.Touch == 2 || e.Template?.StartsWith("F-", StringComparison.Ordinal) == true) { At = e.SentAt }))
            .OrderBy(t => t.Day).ToList();
        var inbound = rows.Where(row => Inbound().IsMatch(Opening(row))).Select(row => Day(row[4])).OfType<DateOnly>()
            .Concat(mine.Where(e => e.ReplyAt is not null).Select(e => DateOnly.FromDateTime(CentralClock.Local(e.ReplyAt!.Value)))).ToList();
        var first = First(lead, real);
        DateOnly? start = touches.Count > 0 ? touches[0].Day : null;
        return new SequenceFacts
        {
            Touches = touches,
            Inbound = inbound,
            NamedRole = first is not null ? RoleTemplates.Contains(first.Template ?? "") : lead.Track == 'A' && !string.IsNullOrWhiteSpace(lead.RoleTitle),
            EmailDay = first?.CentralDay,
            SharedBox = first is not null && TrackAFeed.IsGeneralMailbox(first.To),
            HasThread = !string.IsNullOrWhiteSpace(first?.ThreadId),
            Bounced = first?.Bounced == true || lead.Verified == false,
            Accepted = lead.LinkedInAcceptedAt is not null || rows.Any(row => Accepted().IsMatch(Opening(row))),
            Ended = start is { } since ? Ended(lead, master, since) : null,
        };
    }

    /// <summary>The follow-up's rules for one lead that already had its first email: the verdict, and the email when it passes.</summary>
    public static (CampaignVerdict Verdict, RenderedEmail? Email) Check(LeadRecord lead, FollowUps context, IReadOnlyList<DoNotApply> doNotApply, IReadOnlyList<string[]> master, DateOnly today, DateTimeOffset now)
    {
        if (context.Cold is "on" or "shadow")
        {
            return ColdCheck.Check(lead, context, doNotApply, master, today);
        }
        var first = First(lead, context.Real);
        var answer = first is null ? null : Sequence.Next(Facts(lead, context.Real, master), today);
        if (SecondTouch.Hold(lead, answer) is { } hold)
        {
            return (CampaignVerdict.Hold(hold), null);
        }
        if (context.Mode == CampaignMode.Off)
        {
            return (CampaignVerdict.Hold(SwitchOff), null);
        }
        var recipient = RecipientDomainRule.Check(first!.To, lead.MxChecked);
        if (!recipient.Allowed)
        {
            return (recipient, null);
        }
        var company = CampaignSend.Company(lead);
        var others = context.Logged.Where(e => e.LeadId != lead.Id && !TrackAFeed.IsGeneralMailbox(e.To)).Select(e => new PastSend(e.Key, e.ParentKey, e.Company, e.CentralDay)).ToList();
        var gate = CompanyGate.Check(company, others, doNotApply, today);
        if (!gate.Allowed)
        {
            return (gate, null);
        }
        var thread = LiveThreadRule.Check(company.Names, [.. master.Where(row => !Person(row, lead))], today);
        if (!thread.Allowed)
        {
            return (thread, null);
        }
        var email = TemplateRender.Reply(CampaignTemplate.FollowUp, TemplateRender.Values(lead, now), Subject(first.Subject));
        if (!email.Complete)
        {
            return (CampaignVerdict.Hold("blank: " + string.Join(", ", email.Blanks)), null);
        }
        if (email.Text!.Contains("http", StringComparison.OrdinalIgnoreCase) || email.Text.Contains("www.", StringComparison.OrdinalIgnoreCase))
        {
            return (CampaignVerdict.Hold(HasLink), null);
        }
        var tells = Tells.Find(email.Subject + "\n" + email.Text);
        return tells.Count > 0 ? (CampaignVerdict.Hold("tell in the email: " + string.Join(", ", tells)), null) : (CampaignVerdict.Pass, email);
    }

    /// <summary>The follow-up's subject: "Re: " and the first email's, never "Re: Re: ".</summary>
    public static string Subject(string? first) =>
        (first ?? string.Empty).StartsWith("Re: ", StringComparison.OrdinalIgnoreCase) ? first! : "Re: " + first;

    /// <summary>The mail for a follow-up that passed: to the first email's address, in its thread, answering its Message-Id.</summary>
    public static OutgoingMail Mail(LoggedEmail first, RenderedEmail email) =>
        new(first.To!, email.Subject!, email.Text!, email.Html!) { ThreadId = first.ThreadId, InReplyTo = first.RfcMessageId };

    /// <summary>
    /// Writes the day's follow-up would-sends (FOLLOWUP_SEND=shadow) to campaign/shadow/followup-&lt;day&gt;.md, each with its
    /// address, thread and whole text, and answers its part of the pass line.
    /// </summary>
    public static async Task<string> ShadowAsync(IMergeStore store, DateOnly day, IReadOnlyList<(LeadRecord Lead, RenderedEmail Email, LoggedEmail First)> emails, CancellationToken ct)
    {
        var text = new System.Text.StringBuilder(string.Create(CultureInfo.InvariantCulture, $"# Follow-up would-sends, {day:yyyy-MM-dd} (FOLLOWUP_SEND=shadow, nothing sent)\n"));
        foreach (var (lead, email, first) in emails)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"\n## {lead.CompanyName}: {lead.ContactName}, {lead.ContactTitle}\n- To: {first.To}\n- Template: F v1, a reply to {first.Template} sent {first.CentralDay:yyyy-MM-dd}\n- Thread: {first.ThreadId}\n- Subject: {email.Subject}\n\n{email.Text}");
        }
        string path = ShadowPath(day);
        await store.EnsureFolderAsync(PostedFeed.ShadowFolder, ct);
        await store.WriteAsync(path, TrackerCsvText.Encode(text.ToString()), ct);
        return string.Create(CultureInfo.InvariantCulture, $" | follow-up shadow: {emails.Count} would-send in {path}");
    }

    /// <summary>Why the sequence ended outside it: a rejection or a closed status for the company, or a screen booked, after the first touch.</summary>
    private static string? Ended(LeadRecord lead, IReadOnlyList<string[]> master, DateOnly since)
    {
        foreach (var row in master.Where(row => row.Length >= 7 && ApplicationCap.Same(row[2], lead.CompanyName) && Day(row[4]) is { } day && day >= since))
        {
            string opening = Opening(row);
            if (Closed().IsMatch(opening))
            {
                return "posting closed";
            }
            if (Screen().IsMatch(opening))
            {
                return "screen booked";
            }
        }
        return null;
    }

    /// <summary>A verified outbound LinkedIn touch: an invite seen on the sent page, an InMail, a message; never an inbound, an accept or a record.</summary>
    private static bool LinkedInTouch(string[] row) =>
        row[3].Contains("LinkedIn", StringComparison.OrdinalIgnoreCase) && !row[3].Contains("comment", StringComparison.OrdinalIgnoreCase)
        && !NotOutbound().IsMatch(Opening(row)) && (VerifiedTouch.Is(row[6]) || PostedFeed.DayZeroTouch(row[6]));

    private static string Opening(string[] row) => row[6].TrimStart()[..Math.Min(TrackerRows.OpeningLength, row[6].TrimStart().Length)];

    private static DateOnly? Day(string cell) =>
        DateOnly.TryParseExact((cell ?? string.Empty).Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static int? Count(string cell) => int.TryParse((cell ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthesis();

    [GeneratedRegex(@"^\s*(Dr|Mr|Mrs|Ms)\.?\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Title();

    [GeneratedRegex(@"\s[A-Za-z]\.?\s")]
    private static partial Regex Initial();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^\W*(INBOUND|REPLY RECEIVED|EMAIL RECEIVED|RECEIVED)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Inbound();

    [GeneratedRegex(@"^\W*(CONNECTION|INVITE|INVITATION) ACCEPTED\b", RegexOptions.IgnoreCase)]
    private static partial Regex Accepted();

    [GeneratedRegex(@"^\W*(INBOUND|REPLY RECEIVED|EMAIL RECEIVED|RECEIVED|INVITATION RECEIVED|(CONNECTION |INVITE |INVITATION )?ACCEPTED|NETWORK ONLY|REJECTION|RECEIPT|BOUNCE)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotOutbound();

    [GeneratedRegex(@"^\W*(REJECTION|ATS REJECT|STATUS: CLOSED)", RegexOptions.IgnoreCase)]
    private static partial Regex Closed();

    [GeneratedRegex(@"^\W*(INTERVIEW|RECRUITER SCREEN|PHONE SCREEN|SCREEN (BOOKED|SCHEDULED))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Screen();
}
