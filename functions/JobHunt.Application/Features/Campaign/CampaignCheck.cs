namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The send's rules for one lead, in the review's order (CampaignSend): the former employer, do-not-email, an address with
/// its public source, not bounced, the follow-up's own rules for a lead already emailed (DaySeven), MX, the company's 30 days
/// and the do-not-apply list, a live thread, a named person's address and never a shared box, the Track A wait, no blank,
/// WhatTheyDo (none for the no-role first touch, N v1), no tell, sixty words or seventy-five for a fit-line template (the fit line's fallback
/// first, FitLine; EmailWords.MaxFor) or Template C (B v2 in its place past that, AuditSplit), and "applied today" only when true.
/// </summary>
public static class CampaignCheck
{
    /// <summary>
    /// A lead with no pair of phrases takes the pair another lead at the same company carries for the same posting, when that
    /// pair passes the fit line's guards against the posting's stored text, the newest such lead first: the domain search
    /// reads no posting, and the leaders lane's row for the same posting already read it. No other source: with no such lead
    /// the row keeps its blanks and renders the fallback. A row that carries a pair of its own keeps it.
    /// </summary>
    public static LeadRecord Borrow(LeadRecord lead, IEnumerable<LeadRecord> others, string? postingText) =>
        (!string.IsNullOrWhiteSpace(lead.AskFor1) && !string.IsNullOrWhiteSpace(lead.AskFor2)) || lead.PostingUrl is not { Length: > 0 } url ? lead
        : others.Where(o => o.Id != lead.Id && string.Equals(o.Company.Key, lead.Company.Key, StringComparison.OrdinalIgnoreCase)
                && string.Equals(o.PostingUrl, url, StringComparison.Ordinal) && FitLine.Build(o.AskFor1, o.AskFor2, null, postingText).Full)
            .OrderByDescending(o => o.CreatedAt).Select(o => lead with { AskFor1 = o.AskFor1, AskFor2 = o.AskFor2 }).FirstOrDefault() ?? lead;

    /// <summary>The rules for one lead in order (ADR-118): the verdict, the rendered email when it passes, and whether a hold marks the row.</summary>
    public static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Run(
        LeadRecord lead, IReadOnlyList<PastSend> sends, IReadOnlyList<DoNotApply> doNotApply, IReadOnlyList<string[]> master, DateOnly today, DateTimeOffset now, FollowUps followUps,
        string? postingText = null, bool noRole = false)
    {
        var company = CampaignSend.Company(lead);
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
        if (lead.Touches > 0)
        {
            // An emailed lead's one next email is the Day 7 follow-up in its own thread, with rules of its own (DaySeven).
            var (verdict, reply) = DaySeven.Check(lead, followUps, doNotApply, master, today, now);
            return (verdict, reply, false);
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
            return (CampaignVerdict.Hold(CampaignSend.SharedBoxNamed), null, false);
        }
        // No first touch goes to a shared box, not even one greeted as the company's mailbox (the record: the generic HR inboxes
        // are the ones that fail). The lead waits on a person the domain search names (LeaderSearch).
        if (LeadSpool.IsCompanyMailbox(lead.ContactTitle))
        {
            return (CampaignVerdict.Hold(CampaignSend.SharedBoxWaits), null, false);
        }
        // A cold note goes to the engineering leader the search aimed at (RULE 73), never to a partners, sales or field title.
        if (lead.Track == 'B' && LeaderTitles.IsCustomerFacing(lead.ContactTitle))
        {
            return (CampaignVerdict.Hold(LeaderTitles.NotALeader), null, false);
        }
        // The domain search knows no company size, so a CTO or CEO it named is held: RULE 73 reads an unknown size as 200 and up.
        if (LeaderTitles.IsDomainSearchRow(lead.CreatedBy) && LeaderTitles.IsChief(lead.ContactTitle))
        {
            return (CampaignVerdict.Hold(LeaderTitles.ChiefUnknownSize), null, false);
        }
        if (LeaderTitles.IsDomainSearchRow(lead.CreatedBy) && LeaderTitles.IsPlainManager(lead.ContactTitle))
        {
            return (CampaignVerdict.Hold(LeaderTitles.ManagerUnknownSize), null, false);
        }
        // A posted lead before its application waits on its Day 2 (PostedFeed.DayTwo); every other Track A lead on its seven days.
        string? wait = lead.Track != 'A' ? null : PostedFeed.IsPosted(lead.CreatedBy) && lead.AppliedAt is null ? PostedFeed.DayTwo(lead, master, today).Hold
            : AppliedWhen.Check(lead.AppliedAt, now) is { Allowed: false } applied ? applied.Reason : null;
        if (wait is not null)
        {
            return (CampaignVerdict.Hold(wait), null, false);
        }
        var template = CampaignTemplate.For(lead, noRole);
        if (template.Text.Contains("{WhatTheyDo}", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(lead.WhatTheyDo))
        {
            // A row the domain search wrote has no clause yet: it waits, counted, for the lead run to write one.
            return (CampaignVerdict.Hold(LeaderSearch.NoWhatTheyDo), null, false);
        }
        var fit = template.Text.Contains(FitLine.Slot, StringComparison.Ordinal) ? FitLine.Build(lead.AskFor1, lead.AskFor2, lead.ProofKey, postingText) : null;
        var values = TemplateRender.Values(lead, now, fit?.Line);
        var email = TemplateRender.Render(template, values, TemplateRender.OptionalFor(lead));
        if (!email.Complete)
        {
            return (CampaignVerdict.Hold("blank: " + string.Join(", ", email.Blanks)), null, true);
        }
        int max = EmailWords.MaxFor(template);
        if (fit is { Full: true } && EmailWords.Count(email.Text!) > max)
        {
            // The full line runs the email past its cap (a long title, named twice by A v7 and P v6): the clause alone goes.
            fit = fit with { Line = FitLine.Fallback(lead.ProofKey), Full = false, Why = $"over {EmailWords.Words(max)} words" };
            values = TemplateRender.Values(lead, now, fit.Line);
            email = TemplateRender.Render(template, values, TemplateRender.OptionalFor(lead));
        }
        if (template.Id == CampaignTemplate.AuditId && EmailWords.Count(email.Text!) > max)
        {
            // A long name and clause run C past its seventy-five words: the lead keeps B v2, so the split moves no lead's send.
            template = CampaignTemplate.For(lead.Track);
            max = EmailWords.MaxFor(template);
            email = TemplateRender.Render(template, values, TemplateRender.OptionalFor(lead));
        }
        email = email with { FullFit = fit?.Full, Template = template };
        if (template.Text.Contains("{WhatTheyDo}", StringComparison.Ordinal) && WhatTheyDoRule.Check(lead.WhatTheyDo, company.Names) is { } what)
        {
            return (CampaignVerdict.Hold(what), null, true);
        }
        var tells = Tells.Find(email.Subject + "\n" + email.Text);
        if (tells.Count > 0)
        {
            return (CampaignVerdict.Hold("tell in the email: " + string.Join(", ", tells)), null, true);
        }
        // The title is the posting's, so an A email over its cap holds this send and does not mark the lead.
        int words = lead.Track == 'A' ? EmailWords.Count(email.Text ?? string.Empty) : 0;
        if (words > max)
        {
            return (CampaignVerdict.Hold($"over {EmailWords.Words(max)} words: {words}"), null, false);
        }
        // v1 of Template A says "so I applied today" in words: it goes out only when that is true (F8).
        if (lead.Track == 'A' && template.Text.Contains("applied today", StringComparison.Ordinal) && values["AppliedWhen"] != "today")
        {
            return (CampaignVerdict.Hold($"template A {template.Version} says applied today: applied {values["AppliedWhen"]}"), null, false);
        }
        return (CampaignVerdict.Pass, email, false);
    }
}
