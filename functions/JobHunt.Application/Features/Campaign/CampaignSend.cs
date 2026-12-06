using System.Globalization;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The send (ADR-118): every open lead through the rules in the review's order, the ones that pass ranked, and
/// as many as today's cap allows written (shadow) or sent (on). The order: the former employer, do-not-email,
/// an address with its public source, MX found, a business domain, the do-not-apply list and the 30 days, a
/// live thread, a Track A lead's address a named person's and not a general mailbox, Track A within seven days of
/// the application, no blank, WhatTheyDo when the template says it, no tell in the rendered email; then the cap and
/// the ramp, and the order: Track A first by its oldest application, then the LinkedIn order and Strength, 2 more at a company on the morning's hiring-signal file. Idempotent by the log: a second firing
/// on the same Central day finds the day's count already at the cap. A held lead's reason is counted; a lead
/// whose own words fail (a blank, WhatTheyDo, a tell) is marked Blocked for the next lead run.
/// </summary>
public sealed class CampaignSend(ILeadStore leads, IEmailLog log, IMailSender mail, IMergeStore store, TimeProvider time)
{
    /// <summary>One line a pass on the share.</summary>
    public const string PassLog = "campaign/pass.log";

    /// <summary>
    /// The hold for a shared box (press@, info@) under a person's greeting: whoever reads that box is not the leader
    /// the email names. The finder asks for the person's own address instead (AddressSearch).
    /// </summary>
    public const string SharedBoxNamed = "shared mailbox under a person's name: waits on the person's own address";

    /// <summary>The wait between two real sends; the tests set it to nothing.</summary>
    public TimeSpan Spacing { get; init; } = CampaignRules.Spacing;

    /// <summary>POSTED_SEND: a posted lead (PostedFeed) is held (off), written to campaign/shadow/ and never sent (shadow), or sent (on).</summary>
    public CampaignMode Posted { get; init; }

    /// <summary>Gmail's Sent, which settles a recorded send whose outcome is not known; with none, such a row is left as sent.</summary>
    public ISentSearch? SentBox { get; init; }

    /// <summary>Runs one pass in a mode.</summary>
    public async Task<CampaignPassResult> RunAsync(CampaignMode mode, CancellationToken ct)
    {
        var empty = new Dictionary<string, int>(StringComparer.Ordinal);
        if (mode == CampaignMode.Off)
        {
            return new CampaignPassResult("unchanged", 0, 0, 0, empty, "off");
        }
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        bool shadow = mode == CampaignMode.Shadow;
        string settled = SentBox is { } box ? await new UnstampedSends(log, box).SettleAsync(now, ct) : string.Empty;
        var logged = (await log.SinceAsync(today.AddDays(-(ThirtyDayRule.WindowDays + 1)), ct)).Where(e => e.Shadow == shadow).ToList();
        int already = logged.Count(e => e.CentralDay == today);
        int? dayOfOn = shadow ? null : (await log.OnDaysAsync(ct)).Count(day => day < today) + 1;
        int left = CampaignRules.Left(already, dayOfOn);
        var open = await leads.OpenAsync(ct);
        if (left == 0)
        {
            return new CampaignPassResult("unchanged", open.Count, 0, 0, empty, $"{Word(mode)}: {already} already today, cap {CampaignRules.CapFor(dayOfOn)}{settled}");
        }

        var master = TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct)))
            .Where(row => row.Length >= 7 && int.TryParse(row[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _)).ToList();
        string rules = await store.ExistsAsync("systemRules.md", ct) ? TrackerCsvText.Decode(await store.ReadAsync("systemRules.md", ct)) : string.Empty;
        var doNotApply = ApplicationCap.DoNotApplyList(rules);
        var hiring = HiringNow.Companies(await store.ExistsAsync(HiringNow.TsvPath, ct) ? TrackerCsvText.Decode(await store.ReadAsync(HiringNow.TsvPath, ct)) : string.Empty);
        var sends = logged.Select(e => new PastSend(e.Key, e.ParentKey, e.Company, e.CentralDay)).ToList();
        // A send to a shared box never reached a person, so it starts no 30 days for an email to a person's own address
        // (ADR-118, the addendum on the paid finder). A shared box itself still waits out the 30 days after any send.
        var personSends = logged.Where(e => !TrackAFeed.IsGeneralMailbox(e.To)).Select(e => new PastSend(e.Key, e.ParentKey, e.Company, e.CentralDay)).ToList();

        var held = new Dictionary<string, int>(StringComparer.Ordinal);
        var ready = new List<(LeadRecord Lead, RenderedEmail Email, RankedLead Rank)>();
        foreach (var lead in open)
        {
            bool posted = PostedFeed.IsPosted(lead.CreatedBy) && lead.AppliedAt is null;
            var (verdict, email, block) = posted && Posted == CampaignMode.Off ? (CampaignVerdict.Hold(PostedFeed.SwitchOff), null, false)
                : Check(lead, TrackAFeed.IsGeneralMailbox(lead.ContactEmail) ? sends : personSends, doNotApply, master, today, now);
            if (!verdict.Allowed)
            {
                string reason = verdict.Reason.Split(':')[0];
                held[reason] = held.GetValueOrDefault(reason) + 1;
                if (block)
                {
                    await leads.BlockAsync(lead.Id, verdict.Reason, ct);
                }
                continue;
            }
            int strength = Strength.Score(Inputs(lead), today, lead.StrengthStep, HiringNow.Has(hiring, Company(lead).Names));
            int linkedIn = LinkedInOrder.Rank(lead.LinkedInAcceptedAt, lead.LinkedInInviteSentAt, now);
            ready.Add((lead, email!, new RankedLead(lead.Id, linkedIn, strength, lead.CreatedAt) { Track = lead.Track, AppliedAt = lead.AppliedAt, Posted = posted, DayZero = posted ? PostedFeed.DayTwo(lead, master, today).DayZero : null }));
        }

        int written = 0;
        var emails = new List<(LeadRecord Lead, RenderedEmail Email)>();
        var threads = new Dictionary<long, string>();
        var chosenCompanies = new List<PastSend>();
        var wouldSend = new List<(LeadRecord Lead, RenderedEmail Email)>();
        foreach (var rank in SendOrder.Sort(ready.Select(r => r.Rank)))
        {
            if (written >= left)
            {
                break;
            }
            var (lead, email, _) = ready.Single(r => r.Rank.LeadId == rank.LeadId);
            if (!ThirtyDayRule.Check(Company(lead), chosenCompanies, today).Allowed)
            {
                held["30-day rule"] = held.GetValueOrDefault("30-day rule") + 1;
                continue;
            }
            if (rank.Posted && Posted == CampaignMode.Shadow)
            {
                wouldSend.Add((lead, email));
                continue;
            }
            if (written > 0 && !shadow)
            {
                await Task.Delay(Spacing, time, ct);
            }
            var outgoing = new OutgoingMail(lead.ContactEmail!, email.Subject!, email.Text!, email.Html!);
            if (!shadow && mail.HeldReason(outgoing) is { } heldToday)
            {
                // A no-email day (NoEmailDayGate): nothing goes, nothing is written or counted, and the next open day sends.
                held[heldToday] = held.GetValueOrDefault(heldToday) + 1;
                break;
            }
            var template = CampaignTemplate.For(lead);
            // The row first, ids empty, stamped after the send: from 11/21 to 11/25 a write after the send threw and five emails
            // went with no row. Now a refused write sends nothing, and a send that throws leaves a row SettleAsync settles.
            long id = await log.WriteAsync(new EmailRecord
            {
                LeadId = lead.Id,
                Key = lead.Company.Key,
                ParentKey = lead.Company.ParentKey,
                Company = lead.CompanyName,
                To = lead.ContactEmail!,
                TemplateId = template.Id,
                TemplateVersion = template.Version,
                Subject = email.Subject!,
                BodyText = email.Text!,
                BodyHtml = email.Html!,
                SentAt = time.GetUtcNow(),
                CentralDay = today,
                Touch = 1,
                Shadow = shadow,
                RefCode = lead.RefCode,
            }, ct);
            var (sent, refused) = shadow ? (null, null) : await UnstampedSends.SendAsync(log, mail, id, outgoing, ct);
            if (refused is not null)
            {
                held[refused] = held.GetValueOrDefault(refused) + 1;
                break;
            }
            chosenCompanies.Add(new PastSend(lead.Company.Key, lead.Company.ParentKey, lead.CompanyName, today));
            emails.Add((lead, email));
            if (sent is not null)
            {
                threads[lead.Id] = sent.ThreadId;
            }
            written++;
        }

        string postedWords = wouldSend.Count > 0 ? await PostedFeed.ShadowAsync(store, today, wouldSend, ct) : string.Empty;
        string heldWords = held.Count == 0 ? "none" : string.Join(", ", held.OrderByDescending(h => h.Value).ThenBy(h => h.Key, StringComparer.Ordinal).Select(h => $"{h.Value} {h.Key}"));
        string line = $"{Word(mode)}: {open.Count} open, {ready.Count} eligible, {written} {(shadow ? "written" : "sent")} of {left} left today | held: {heldWords}{settled}{postedWords}";
        string came = written > 0 ? (shadow ? "planned" : "success") : "unchanged";
        var sources = open.Where(l => l.ContactEmail is not null && l.EmailSource is not null)
            .GroupBy(l => CampaignReport.SourceKind(l.EmailSource!, l.Company.Key)).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        return new CampaignPassResult(came, open.Count, ready.Count, written, held, line) { Emails = emails, AddressesBySource = sources, Threads = threads };
    }

    /// <summary>
    /// Whether a catch-up pass is due in the 12 or 16 o'clock hour (CentralClock.IsCatchUpHour): the pass log holds no line
    /// for the Central day that says "sent of", so the 8 o'clock pass failed or never ran. A second pass the same day sends
    /// only what the day's count has room for (IX_EmailsSent_Lead_Touch_Sent).
    /// </summary>
    public static bool CatchUpDue(string passLog, DateOnly today) =>
        !passLog.Split('\n').Any(line => line.StartsWith(today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal) && line.Contains(" sent of ", StringComparison.Ordinal));

    /// <summary>The rules for one lead in order: the verdict, the rendered email when it passes, and whether a hold marks the row.</summary>
    public static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Check(
        LeadRecord lead, IReadOnlyList<PastSend> sends, IReadOnlyList<DoNotApply> doNotApply, IReadOnlyList<string[]> master, DateOnly today, DateTimeOffset now)
    {
        var company = Company(lead);
        var former = company.Names.Select(n => FormerEmployers.Of(n, null)).FirstOrDefault(e => e is not null)
            ?? FormerEmployers.Of(null, lead.ContactEmail ?? company.Key)
            ?? FormerEmployers.Of(null, company.Key);
        if (former is not null)
        {
            return (CampaignVerdict.Hold($"former employer: {former.Name}"), null, false);
        }
        if (lead.Company.DoNotEmail)
        {
            return (CampaignVerdict.Hold("do not email: the company asked"), null, false);
        }
        if (string.IsNullOrWhiteSpace(lead.ContactEmail))
        {
            return (CampaignVerdict.Hold(lead.Track == 'A' ? TrackAFeed.NoNamedAddress : "no address: no public source yet, finder none"), null, false);
        }
        if (string.IsNullOrWhiteSpace(lead.EmailSource) || !lead.EmailSource.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return (CampaignVerdict.Hold("no source: an address without its public page"), null, false);
        }
        if (lead.Verified == false)
        {
            return (CampaignVerdict.Hold("bounced: the address took no mail"), null, false);
        }
        if (SecondTouch.Hold(lead) is { } secondTouch)
        {
            return (CampaignVerdict.Hold(secondTouch), null, false);
        }
        var recipient = RecipientDomainRule.Check(lead.ContactEmail, lead.MxChecked);
        if (!recipient.Allowed)
        {
            return (recipient, null, false);
        }
        var gate = CompanyGate.Check(company, sends, doNotApply, today);
        if (!gate.Allowed)
        {
            return (gate, null, false);
        }
        var thread = LiveThreadRule.Check(company.Names, PostedFeed.IsPosted(lead.CreatedBy) ? [.. master.Where(row => !PostedFeed.OwnDayZero(row, lead))] : master, today);
        if (!thread.Allowed)
        {
            return (thread, null, false);
        }
        if (lead.Track == 'A' && (LeadSpool.IsCompanyMailbox(lead.ContactTitle) || TrackAFeed.IsGeneralMailbox(lead.ContactEmail)))
        {
            return (CampaignVerdict.Hold(TrackAFeed.NoNamedAddress), null, false);
        }
        if (TrackAFeed.IsGeneralMailbox(lead.ContactEmail) && !LeadSpool.IsCompanyMailbox(lead.ContactTitle))
        {
            return (CampaignVerdict.Hold(SharedBoxNamed), null, false);
        }
        // A posted lead before its application waits on its Day 2 (PostedFeed.DayTwo); every other Track A lead on its seven days.
        string? wait = lead.Track != 'A' ? null : PostedFeed.IsPosted(lead.CreatedBy) && lead.AppliedAt is null ? PostedFeed.DayTwo(lead, master, today).Hold
            : AppliedWhen.Check(lead.AppliedAt, now) is { Allowed: false } applied ? applied.Reason : null;
        if (wait is not null)
        {
            return (CampaignVerdict.Hold(wait), null, false);
        }
        var template = CampaignTemplate.For(lead);
        var values = TemplateRender.Values(lead, now);
        var email = TemplateRender.Render(template, values, TemplateRender.OptionalFor(lead));
        if (!email.Complete)
        {
            return (CampaignVerdict.Hold("blank: " + string.Join(", ", email.Blanks)), null, true);
        }
        if (template.Text.Contains("{WhatTheyDo}", StringComparison.Ordinal) && WhatTheyDoRule.Check(lead.WhatTheyDo, company.Names) is { } what)
        {
            return (CampaignVerdict.Hold(what), null, true);
        }
        var tells = Tells.Find(email.Subject + "\n" + email.Text);
        if (tells.Count > 0)
        {
            return (CampaignVerdict.Hold("tell in the email: " + string.Join(", ", tells)), null, true);
        }
        // The title is the posting's, so an A email over sixty words holds this send and does not mark the lead.
        int words = lead.Track == 'A' ? EmailWords.Count(email.Text ?? string.Empty) : 0;
        if (words > EmailWords.Max)
        {
            return (CampaignVerdict.Hold($"over sixty words: {words}"), null, false);
        }
        // v1 of Template A says "so I applied today" in words: it goes out only when that is true (F8).
        if (lead.Track == 'A' && template.Text.Contains("applied today", StringComparison.Ordinal) && values["AppliedWhen"] != "today")
        {
            return (CampaignVerdict.Hold($"template A {template.Version} says applied today: applied {values["AppliedWhen"]}"), null, false);
        }
        return (CampaignVerdict.Pass, email, false);
    }

    /// <summary>The lead's company as the company rules key it, its email's own name among its names.</summary>
    public static CampaignCompany Company(LeadRecord lead) =>
        new(lead.Company.Key, lead.Company.ParentKey, [.. lead.Company.Names.Append(lead.CompanyName).Distinct(StringComparer.OrdinalIgnoreCase)]);

    /// <summary>The stored facts Strength reads.</summary>
    public static StrengthInputs Inputs(LeadRecord lead) => new(
        Enum.TryParse<RemoteStance>(lead.Company.RemoteStance, out var stance) ? stance : RemoteStance.Unknown,
        lead.Company.DotNetEvidence,
        lead.Track == 'A',
        lead.BandTop,
        lead.GhostScore,
        lead.FirstSeen,
        lead.Company.LastDotNetPostingAt);

    private static string Word(CampaignMode mode) => mode == CampaignMode.On ? "on" : "shadow";
}
