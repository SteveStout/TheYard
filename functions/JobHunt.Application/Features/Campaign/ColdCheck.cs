namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The email half of COLDFOLLOWUP (ColdFollowUp): an emailed campaign lead whose first email had no reply
/// gets ONE follow-up in that email's thread, 7 to 13 days after it went, in Steve's approved text, the role question when
/// the first email named a role and the stay-in-contact question when it did not. Every hold that falls on a follow-up
/// already due carries <see cref="ColdFollowUp.HeldPrefix"/>, so the day's ledger and the 07:30 card can say why it waited.
/// </summary>
public static class ColdCheck
{
    /// <summary>The template a cold follow-up is recorded under: F v2 when the first email named a role, F v3 when it did not.</summary>
    public static CampaignTemplate Template(bool role) => new("F", role ? "v2" : "v3", role ? ColdFollowUp.RoleVersion : ColdFollowUp.NoRoleVersion);

    /// <summary>The verdict for one emailed lead, and the email when it passes.</summary>
    public static (CampaignVerdict Verdict, RenderedEmail? Email) Check(LeadRecord lead, FollowUps context, IReadOnlyList<DoNotApply> doNotApply, IReadOnlyList<string[]> master, DateOnly today)
    {
        if (lead.Touches >= 2)
        {
            return (CampaignVerdict.Hold(SecondTouch.NoThird), null);
        }
        if (TrackAFeed.IsGeneralMailbox(lead.ContactEmail))
        {
            return (CampaignVerdict.Hold(SecondTouch.NoSharedBox), null);
        }
        var first = DaySeven.First(lead, context.Real);
        if (first is null)
        {
            return (CampaignVerdict.Hold(SecondTouch.WindowPassed), null);
        }
        var facts = DaySeven.Facts(lead, context.Real, master);
        var answer = Sequence.NextCold(facts, today);
        if (answer.Due != Sequence.Email)
        {
            return (CampaignVerdict.Hold(answer.Reason switch
            {
                Sequence.NotDue => SecondTouch.NotDue,
                Sequence.NoThread => SecondTouch.NoThread,
                Sequence.WindowPassed => SecondTouch.WindowPassed,
                Sequence.SharedBox => SecondTouch.NoSharedBox,
                null => SecondTouch.Prefix + "due on LinkedIn",
                var reason => SecondTouch.Prefix + reason,
            }), null);
        }
        // Due from here on: each hold below is a follow-up that waited, and says so.
        if (context.Mode == CampaignMode.Off)
        {
            return Held("FOLLOWUP_SEND is off");
        }
        var recipient = RecipientDomainRule.Check(first.To, lead.MxChecked);
        if (!recipient.Allowed)
        {
            return Held(recipient.Reason);
        }
        var company = CampaignSend.Company(lead);
        var others = context.Logged.Where(e => e.LeadId != lead.Id && !TrackAFeed.IsGeneralMailbox(e.To)).Select(e => new PastSend(e.Key, e.ParentKey, e.Company, e.CentralDay)).ToList();
        var gate = CompanyGate.Check(company, others, doNotApply, today);
        if (!gate.Allowed)
        {
            return Held(gate.Reason);
        }
        var thread = LiveThreadRule.Check(company.Names, [.. master.Where(row => !DaySeven.Person(row, lead))], today);
        if (!thread.Allowed)
        {
            return Held(thread.Reason);
        }
        if (ColdHistory.EarlierOutbound(master, lead, first.CentralDay) is { } earlier)
        {
            return Held($"not our first message: an earlier touch went (Count {earlier})");
        }
        if (ColdHistory.CompanyEnded(master, company.Names) is { } ended)
        {
            return Held($"the company rejected, closed or withdrew (Count {ended})");
        }
        if (ColdFollowUp.First(lead.FirstName, lead.ContactName) is not { } name)
        {
            return Held("first name missing or doubtful");
        }
        string? role = facts.NamedRole ? lead.RoleTitle?.Trim() : null;
        if (facts.NamedRole && string.IsNullOrWhiteSpace(role))
        {
            return Held("the first email named a role and the lead has no role title");
        }
        if (context.Mint is null)
        {
            return Held("no link code");
        }
        string code = context.Mint();
        var blanks = context.Blanks.GetValueOrDefault(SequencePass.PersonKey(lead.Company.Key, lead.ContactName)) ?? ColdBlanks.None;
        string text = ColdFollowUp.Text(name, role, blanks, code);
        var problems = ColdFollowUp.Problems(text, code);
        if (problems.Count > 0)
        {
            return Held("text check: " + string.Join(", ", problems));
        }
        var template = Template(role is not null);
        return (CampaignVerdict.Pass, new RenderedEmail(DaySeven.Subject(first.Subject), text, ColdFollowUp.Html(name, role, blanks, code), []) { Template = template, Code = code });
    }

    /// <summary>Why a cold follow-up may not go into the first email's thread right now, or null: the thread read, or no reader.</summary>
    public static async Task<string?> ThreadHoldAsync(IThreadRead? threads, LoggedEmail first, CancellationToken ct)
    {
        if (threads is null || string.IsNullOrWhiteSpace(first.ThreadId))
        {
            return ColdFollowUp.HeldPrefix + "the thread could not be read";
        }
        try
        {
            return (await threads.ReadAsync(first.ThreadId, ct)).Hold is { } hold ? ColdFollowUp.HeldPrefix + hold : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ColdFollowUp.HeldPrefix + "the thread could not be read";
        }
    }

    /// <summary>Whether a hold fell on a follow-up already due.</summary>
    public static bool IsDueHold(string reason) => reason.StartsWith(ColdFollowUp.HeldPrefix, StringComparison.Ordinal);

    private static (CampaignVerdict, RenderedEmail?) Held(string why) => (CampaignVerdict.Hold(ColdFollowUp.HeldPrefix + why), null);
}
