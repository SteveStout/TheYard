using System.Globalization;
using JobHunt.Domain.Shared.Companies;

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

    /// <summary>The hold for a lead whose only address is a shared box greeted as the company's mailbox: no first touch goes to one.</summary>
    public const string SharedBoxWaits = "shared mailbox: waits on a person";

    /// <summary>The wait between two real sends; the tests set it to nothing.</summary>
    public TimeSpan Spacing { get; init; } = CampaignRules.Spacing;

    /// <summary>POSTED_SEND: a posted lead (PostedFeed) is held (off), written to campaign/shadow/ and never sent (shadow), or sent (on).</summary>
    public CampaignMode Posted { get; init; }

    /// <summary>FOLLOWUP_SEND: the Day 7 follow-up (DaySeven) is held (off), written to campaign/shadow/ and never sent (shadow), or sent (on).</summary>
    public CampaignMode FollowUpMode { get; init; }

    /// <summary>NOROLE_EMAIL: the no-role first touch (N v1) for a Track B lead at a company hiring now; off unless the setting is "on".</summary>
    public bool NoRoleEmail { get; init; }

    /// <summary>Whether NOROLE_EMAIL's value turns the no-role first touch on: "on" alone, absent or anything else is off.</summary>
    /// <param name="setting">The app setting's value, or null when absent.</param>
    public static bool NoRoleSwitch(string? setting) => string.Equals(setting?.Trim(), "on", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// NOROLE_EMAIL as the timer reads it: the app setting when it is set at all, otherwise the line "NOROLE_EMAIL: on" in
    /// J:\dispatch\SWITCHES.md's share switches (the box cannot write an app setting without a second sign-in factor, and
    /// an approved switch must not wait on one); absent in both is off.
    /// </summary>
    /// <param name="setting">The app setting's value, or null when absent.</param>
    /// <param name="switches">The switches file's text, empty when it is not on the share.</param>
    public static bool NoRoleSwitch(string? setting, string switches) => NoRoleSwitch(ShareSwitch.Setting(setting, switches, "NOROLE_EMAIL"));

    /// <summary>
    /// Whether a lead's first email is the no-role first touch: the switch is on, the lead is Track B with no email yet, and
    /// one of its company's names is on the morning's hiring-signal file. A lead already emailed never gets it.
    /// </summary>
    /// <param name="lead">The lead.</param>
    /// <param name="on">NOROLE_EMAIL.</param>
    /// <param name="hiring">The hiring-signal file's company keys (HiringNow.Companies).</param>
    public static bool NoRoleFirstTouch(LeadRecord lead, bool on, IReadOnlySet<string> hiring) =>
        on && lead.Track == 'B' && lead.Touches == 0 && HiringNow.Has(hiring, Company(lead).Names);

    /// <summary>Gmail's Sent, which settles a recorded send whose outcome is not known; with none, such a row is left as sent.</summary>
    public ISentSearch? SentBox { get; init; }

    /// <summary>The stored posting texts the fit line's phrases are read against; with none, every fit line is the fallback.</summary>
    public IPostingTexts? Postings { get; init; }

    /// <summary>COLDFOLLOWUP, COLD_EVERY_DAY and the Gmail thread read (ColdSettings); off keeps the Day 7 one-liner as it was.</summary>
    public ColdSettings ColdFollowUps { get; init; } = ColdSettings.Off;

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
        var all = await log.SinceAsync(today.AddDays(-(ThirtyDayRule.WindowDays + 1)), ct);
        var logged = all.Where(e => e.Shadow == shadow).ToList();
        bool cold = ColdFollowUps.Mode is "on" or "shadow";
        var taken = cold ? await new LinkCodes(store).TakenAsync(ct) : [];
        var blanks = cold && await store.ExistsAsync(ColdFollowUp.BlanksPath, ct) ? ColdFollowUp.Blanks(TrackerCsvText.Decode(await store.ReadAsync(ColdFollowUp.BlanksPath, ct))) : new Dictionary<string, ColdBlanks>();
        var followUps = new FollowUps(FollowUpMode, logged, [.. all.Where(e => !e.Shadow)]) { Cold = ColdFollowUps.Mode, Blanks = blanks, Mint = () => RefCodes.New(taken) };
        int already = logged.Count(e => e.CentralDay == today && CampaignRules.Capped(e.Touch, ColdFollowUps.Mode));
        int? dayOfOn = shadow ? null : (await log.OnDaysAsync(ct)).Count(day => day < today) + 1;
        int left = CampaignRules.Left(already, dayOfOn);
        var open = await RoleArrangement.ReadAsync(store, Postings, await leads.OpenAsync(ct), today, ct);
        var ledger = new List<string>();
        if (left == 0 && !cold)
        {
            return new CampaignPassResult("unchanged", open.Count, 0, 0, empty, $"{Word(mode)}: {already} already today, cap {CampaignRules.CapFor(dayOfOn)}{settled}");
        }
        var urls = open.Where(l => l.PostingUrl is { Length: > 0 } && l.Touches == 0).Select(l => l.PostingUrl!).Distinct(StringComparer.Ordinal).ToList();
        var texts = Postings is { } postings && urls.Count > 0 ? await postings.TextsAsync(urls, ct) : new Dictionary<string, string>();

        var master = TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct)))
            .Where(row => row.Length >= 7 && int.TryParse(row[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _)).ToList();
        string rules = await store.ExistsAsync("systemRules.md", ct) ? TrackerCsvText.Decode(await store.ReadAsync("systemRules.md", ct)) : string.Empty;
        var doNotApply = ApplicationCap.DoNotApplyList(rules);
        var hiring = HiringNow.Companies(await store.ExistsAsync(HiringNow.TsvPath, ct) ? TrackerCsvText.Decode(await store.ReadAsync(HiringNow.TsvPath, ct)) : string.Empty);
        var sizes = IcpOrder.Sizes(await store.ExistsAsync(ResearchList.Path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(ResearchList.Path, ct)) : null);
        var sends = logged.Select(e => new PastSend(e.Key, e.ParentKey, e.Company, e.CentralDay)).ToList();
        // A send to a shared box never reached a person, so it starts no 30 days for an email to a person's own address
        // (ADR-118, the addendum on the paid finder). A shared box itself still waits out the 30 days after any send.
        var personSends = logged.Where(e => !TrackAFeed.IsGeneralMailbox(e.To)).Select(e => new PastSend(e.Key, e.ParentKey, e.Company, e.CentralDay)).ToList();

        var held = new Dictionary<string, int>(StringComparer.Ordinal);
        var ready = new List<(LeadRecord Lead, RenderedEmail Email, RankedLead Rank)>();
        foreach (var lead in open)
        {
            bool posted = PostedFeed.IsPosted(lead.CreatedBy) && lead.AppliedAt is null;
            string? text = lead.PostingUrl is { } url ? texts.GetValueOrDefault(url) : null;
            var (verdict, email, block) = posted && Posted == CampaignMode.Off ? (CampaignVerdict.Hold(PostedFeed.SwitchOff), null, false)
                : CampaignCheck.Run(CampaignCheck.Borrow(lead, open, text), TrackAFeed.IsGeneralMailbox(lead.ContactEmail) ? sends : personSends, doNotApply, master, today, now, followUps,
                    text, NoRoleFirstTouch(lead, NoRoleEmail, hiring));
            if (!verdict.Allowed)
            {
                ledger.AddRange(cold && ColdCheck.IsDueHold(verdict.Reason) ? [ColdFollowUp.LedgerLine(today, "email", "held", lead.ContactName, lead.CompanyName, verdict.Reason, "", "", "")] : []);
                string reason = SecondTouch.Key(verdict.Reason);
                held[reason] = held.GetValueOrDefault(reason) + 1;
                if (block)
                {
                    await leads.BlockAsync(lead.Id, verdict.Reason, ct);
                }
                continue;
            }
            int strength = Strength.Score(Inputs(lead), today, lead.StrengthStep, HiringNow.Has(hiring, Company(lead).Names));
            int linkedIn = LinkedInOrder.Rank(lead.LinkedInAcceptedAt, lead.LinkedInInviteSentAt, now);
            ready.Add((lead, email!, new RankedLead(lead.Id, linkedIn, strength, lead.CreatedAt) { Track = lead.Track, AppliedAt = lead.AppliedAt, Posted = posted, DayZero = posted ? PostedFeed.DayTwo(lead, master, today).DayZero : null, FirstEmail = DaySeven.First(lead, followUps.Real)?.CentralDay, Icp = IcpScore.Score(IcpOrder.Inputs(lead, sizes), today) }));
        }

        int written = 0, followed = 0;
        var emails = new List<(LeadRecord Lead, RenderedEmail Email)>();
        var threads = new Dictionary<long, string>();
        var chosenCompanies = new List<PastSend>();
        var wouldSend = new List<(LeadRecord Lead, RenderedEmail Email)>();
        var wouldFollow = new List<(LeadRecord Lead, RenderedEmail Email, LoggedEmail First)>();
        foreach (var rank in SendOrder.Sort(ready.Select(r => r.Rank)))
        {
            var (lead, email, _) = ready.Single(r => r.Rank.LeadId == rank.LeadId);
            bool coldFollowUp = cold && lead.Touches > 0;
            if (written >= left && !coldFollowUp)
            {
                continue;
            }
            if (!coldFollowUp && !ThirtyDayRule.Check(Company(lead), chosenCompanies, today).Allowed)
            {
                held["30-day rule"] = held.GetValueOrDefault("30-day rule") + 1;
                continue;
            }
            // An emailed lead that passed is its Day 7 follow-up: a reply in the first email's thread, counted in the day's cap.
            var first = lead.Touches > 0 ? DaySeven.First(lead, followUps.Real) : null;
            if (coldFollowUp && first is not null && await ColdCheck.ThreadHoldAsync(ColdFollowUps.Threads, first, ct) is { } threadHold)
            {
                held[SecondTouch.Key(threadHold)] = held.GetValueOrDefault(SecondTouch.Key(threadHold)) + 1;
                ledger.Add(ColdFollowUp.LedgerLine(today, "email", "held", lead.ContactName, lead.CompanyName, threadHold, first.ThreadId ?? "", "", ""));
                continue;
            }
            if (first is not null && (FollowUpMode == CampaignMode.Shadow || ColdFollowUps.Mode == "shadow"))
            {
                wouldFollow.Add((lead, email, first));
                ledger.AddRange(coldFollowUp ? [ColdFollowUp.LedgerLine(today, "email", "shadow", lead.ContactName, lead.CompanyName, "would send", first.ThreadId ?? "", email.Code ?? "", email.Template?.Text ?? "")] : []);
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
            var outgoing = (first is not null ? DaySeven.Mail(first, email) : new OutgoingMail(lead.ContactEmail!, email.Subject!, email.Text!, email.Html!)) with { Cold = ColdFollowUps.EveryDay && (first is null || cold) };
            if (!shadow && mail.HeldReason(outgoing) is { } heldToday)
            {
                // A no-email day (NoEmailDayGate): nothing goes, nothing is written or counted, and the next open day sends.
                held[heldToday] = held.GetValueOrDefault(heldToday) + 1;
                break;
            }
            var template = first is not null ? email.Template ?? CampaignTemplate.FollowUp : email.Template ?? CampaignTemplate.For(lead, NoRoleFirstTouch(lead, NoRoleEmail, hiring));
            // The row first, ids empty, stamped after the send: from 11/21 to 11/25 a write after the send threw and five emails
            // went with no row. Now a refused write sends nothing, and a send that throws leaves a row SettleAsync settles.
            long id = await log.WriteAsync(new EmailRecord
            {
                LeadId = lead.Id,
                Key = lead.Company.Key,
                ParentKey = lead.Company.ParentKey,
                Company = lead.CompanyName,
                To = outgoing.To,
                TemplateId = template.Id,
                TemplateVersion = template.Version,
                Subject = email.Subject!,
                BodyText = email.Text!,
                BodyHtml = email.Html!,
                SentAt = time.GetUtcNow(),
                CentralDay = today,
                Touch = first is null ? 1 : 2,
                Shadow = shadow,
                RefCode = lead.RefCode,
                ProofKey = ProofLines.Key(lead.ProofKey),
            }, ct);
            var (sent, refused) = shadow ? (null, null) : await UnstampedSends.SendAsync(log, mail, id, outgoing, ct);
            if (refused is not null)
            {
                held[refused] = held.GetValueOrDefault(refused) + 1;
                ledger.AddRange(coldFollowUp ? [ColdFollowUp.LedgerLine(today, "email", "held", lead.ContactName, lead.CompanyName, ColdFollowUp.HeldPrefix + refused, first?.ThreadId ?? "", "", "")] : []);
                break;
            }
            if (coldFollowUp && sent is not null && email.Code is { } code)
            {
                await new LinkCodes(store).SpoolAsync(code, lead.ContactName, lead.CompanyName, "Email", sent.ThreadId, ColdFollowUp.Lane, time.GetUtcNow(), ct);
                ledger.Add(ColdFollowUp.LedgerLine(today, "email", "sent", lead.ContactName, lead.CompanyName, "", sent.ThreadId, code, email.Template?.Text ?? ""));
            }
            chosenCompanies.Add(new PastSend(lead.Company.Key, lead.Company.ParentKey, lead.CompanyName, today));
            emails.Add((lead, email));
            if (sent is not null)
            {
                threads[lead.Id] = sent.ThreadId;
            }
            written += coldFollowUp ? 0 : 1;
            followed += coldFollowUp ? 1 : 0;
        }
        await ColdLedger.AppendAsync(store, today, ledger, ct);

        string postedWords = wouldSend.Count > 0 ? await PostedFeed.ShadowAsync(store, today, wouldSend, ct) : string.Empty;
        postedWords += wouldFollow.Count > 0 ? await DaySeven.ShadowAsync(store, today, wouldFollow, ct) : string.Empty;
        string heldWords = held.Count == 0 ? "none" : string.Join(", ", held.OrderByDescending(h => h.Value).ThenBy(h => h.Key, StringComparer.Ordinal).Select(h => $"{h.Value} {h.Key}"));
        var firsts = ready.Where(r => r.Rank.FirstEmail is null).Select(r => r.Rank.LeadId).ToHashSet();
        string icp = IcpOrder.Line(firsts.Count, emails.Count(e => firsts.Contains(e.Lead.Id)));
        string line = $"{Word(mode)}: {open.Count} open, {ready.Count} eligible, {written} {(shadow ? "written" : "sent")} of {left} left today{(cold ? $" | cold follow-ups: {followed} {(shadow ? "written" : "sent")}, {wouldFollow.Count} shadow" : string.Empty)} | held: {heldWords}{settled}{postedWords}{Fits(emails)}{icp}{Audit(emails)}";
        string came = written + followed > 0 ? (shadow ? "planned" : "success") : "unchanged";
        var sources = open.Where(l => l.ContactEmail is not null && l.EmailSource is not null)
            .GroupBy(l => CampaignReport.SourceKind(l.EmailSource!, l.Company.Key)).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        return new CampaignPassResult(came, open.Count, ready.Count, written + followed, held, line) { Emails = emails, AddressesBySource = sources, Threads = threads, Room = Math.Max(0, left - written) };
    }

    /// <summary>The pass line's fit part: for each template with a fit line, how many full lines and fallbacks went.</summary>
    public static string Fits(IEnumerable<(LeadRecord Lead, RenderedEmail Email)> emails)
    {
        var counts = emails.Where(e => e.Email.FullFit is not null).GroupBy(e => CampaignTemplate.For(e.Lead) is var t ? t.Id + "-" + t.Version : "")
            .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count(e => e.Email.FullFit == true)} full {g.Count(e => e.Email.FullFit == false)} fallback").ToList();
        return counts.Count == 0 ? string.Empty : " | fit: " + string.Join(", ", counts);
    }

    /// <summary>The pass line's audit part: how many first touches went as Template C and how many as B v2 (AuditSplit), zeros included.</summary>
    public static string Audit(IEnumerable<(LeadRecord Lead, RenderedEmail Email)> emails)
    {
        var versions = emails.Select(e => e.Email.Template is { } t ? t.Id + "-" + t.Version : string.Empty).ToList();
        return $" | audit: {versions.Count(v => v == "C-v1")} C sent, {versions.Count(v => v == "B-v2")} B v2 sent";
    }

    /// <summary>
    /// Whether a catch-up pass is due in the 12 or 16 o'clock hour (CentralClock.IsCatchUpHour): the pass log holds no line
    /// for the Central day that says "sent of", so the 8 o'clock pass failed or never ran. A second pass the same day sends
    /// only what the day's count has room for (IX_EmailsSent_Lead_Touch_Sent).
    /// </summary>
    public static bool CatchUpDue(string passLog, DateOnly today) =>
        !passLog.Split('\n').Any(line => line.StartsWith(today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal) && line.Contains(" sent of ", StringComparison.Ordinal));

    /// <summary>The rules for one lead in order (CampaignCheck): the verdict, the rendered email when it passes, and whether a hold marks the row.</summary>
    public static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Check(
        LeadRecord lead, IReadOnlyList<PastSend> sends, IReadOnlyList<DoNotApply> doNotApply, IReadOnlyList<string[]> master, DateOnly today, DateTimeOffset now, FollowUps? followUps = null) =>
        CampaignCheck.Run(lead, sends, doNotApply, master, today, now, followUps ?? FollowUps.None);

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
