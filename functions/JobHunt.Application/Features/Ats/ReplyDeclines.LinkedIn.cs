using System.Globalization;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The LinkedIn half and the new classes of the decided nos: LINKEDIN_DECLINE's mode, the class checks of P, R and H beside
/// A and B, and a LinkedIn no checked through every gate and written for the box's sending lane (queued) or, in shadow,
/// as the would-send; and the RED nos the reply screen hands over.
/// </summary>
public sealed partial class ReplyDeclines
{
    /// <summary>True when LINKEDIN_DECLINE reads on: a LinkedIn no is queued for the box; false, shadow, writes the would-send.</summary>
    public bool LinkedInOn { get; init; }

    /// <summary>True when LOWBALL_REPLY reads on: a below-range reply (class B) goes out on a channel that is on; false, shadow, writes the would-send.</summary>
    public bool LowballOn { get; init; }

    /// <summary>The LOWBALL_REPLY switch.</summary>
    public const string LowballSetting = "LOWBALL_REPLY";

    /// <summary>Whether a message's no goes out: its channel's switch, and for a below-range reply LOWBALL_REPLY too.</summary>
    /// <param name="target">The message and its request.</param>
    public bool LiveFor(DeclineTarget target) =>
        OnFor(ReplyDraft.IsLinkedIn(target.To.To)) && (target.Request.Class != DeclineClass.Rate || LowballOn);

    /// <summary>His ask from FIT-NUMBERS.md, for the pass's cue on an unknown sender's mail.</summary>
    public Task<PayAsk> AskAsync(CancellationToken ct) => inputs.AskAsync(ct);

    /// <summary>Whether BLACKLIST.md names a person or their firm, for a message that has no address of its own.</summary>
    /// <param name="company">The firm their headline names, or empty.</param>
    /// <param name="person">The person's name.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<bool> BlacklistedAsync(string company, string person, CancellationToken ct) => (await inputs.BlacklistAsync(ct)).Hit(company, person) is not null;

    /// <summary>What an item's decided-no step is told: the switches, the target words and his ask.</summary>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<DeclineAsk> AskForItemAsync(CancellationToken ct) =>
        new(On, await TargetsAsync(ct)) { LinkedInOn = LinkedInOn, LowballOn = LowballOn, Ask = await AskAsync(ct) };

    /// <summary>Queued for the box's LinkedIn sending lane this pass.</summary>
    public int Queued { get; private set; }

    /// <summary>The mode of a channel's nos.</summary>
    /// <param name="linkedIn">True for LinkedIn.</param>
    public bool OnFor(bool linkedIn) => linkedIn ? LinkedInOn : on;

    /// <summary>The text's version a ledger letter is sent in: B, LOWBALL-v2 on email and LOWBALL-v1 on LinkedIn; P, R and H, and every other LinkedIn no, POLITENO-v1; else DECLINE-v2.</summary>
    /// <param name="letter">The class's letter.</param>
    /// <param name="linkedIn">True for LinkedIn.</param>
    public static string VersionOf(string letter, bool linkedIn) => letter == "B" ? (linkedIn ? Lowball.Version : Lowball.EmailVersion) : linkedIn || letter is "P" or "R" or "H" ? PoliteNo.Version : DeclineTemplate.Version;

    /// <summary>The text, its checks and, for email, the mail: B in LOWBALL-v2 on email and v1 on LinkedIn, P, R and H in POLITENO-v1, A and C in DECLINE-v2.</summary>
    private static (string Text, IReadOnlyList<string> Checks, DeclineMail? Mail) Render(DeclineTarget t, bool linkedIn, bool lowball, bool steve, string code, DateTimeOffset now)
    {
        var request = t.Request;
        if (lowball)
        {
            var lowMail = linkedIn ? null : Lowball.Email(request, steve, t.To.Subject, code, now);
            string lowText = lowMail?.Text ?? Lowball.LinkedIn(request, steve, code);
            return (lowText, Lowball.Check(lowText, request, code), lowMail);
        }
        if (linkedIn)
        {
            string text = PoliteNo.LinkedIn(request);
            return (text, PoliteNo.Covers(request.Class, true) ? PoliteNo.Check(text, request, "") : [], null);
        }
        bool polite = PoliteNo.Covers(request.Class, false);
        var mail = polite ? PoliteNo.Email(request, t.To.Subject, code) : DeclineTemplate.Render(request.Class, request.FirstName, request.Role, t.To.Subject, code);
        return (mail.Text, polite ? PoliteNo.Check(mail.Text, request, code) : DeclineTemplate.Check(mail, request.Class, code), mail);
    }

    /// <summary>A LinkedIn no's ledger address: the person's name, so one no a person ever holds across relays.</summary>
    /// <param name="name">The display name.</param>
    /// <param name="request">The request, whose first name stands in when the display name is empty.</param>
    public static string Key(string name, DeclineRequest request) =>
        "linkedin:" + (PoliteNoRules.Person(name) is { Length: > 0 } person ? person : request.FirstName.Trim().ToLowerInvariant());

    /// <summary>Why the request is not its class, or null: A and C on email only, B on both, P, R and H on both.</summary>
    private async Task<string?> ClassAsync(DeclineTarget t, bool linkedIn, IReadOnlyList<string> companies, IReadOnlyList<string[]> tracker, DateOnly day, CancellationToken ct)
    {
        var request = t.Request;
        return request.Class switch
        {
            DeclineClass.OffTarget => linkedIn ? "class A: email only" : DeclineRules.OffTarget(request, t.Text, await inputs.TargetsAsync(ct)),
            DeclineClass.Rate => LowballRules.Below(request, t.Text, await inputs.AskAsync(ct)),
            DeclineClass.Pitch => PoliteNoRules.Pitch(request, t.Text),
            DeclineClass.Repeat => PoliteNoRules.Repeat(request, t.Text, t.Name, companies, tracker, day),
            DeclineClass.InPerson => PoliteNoRules.InPerson(request, t.Text),
            _ => linkedIn ? "class C: email only" : null,
        };
    }

    /// <summary>A LinkedIn no that passed every gate: its text written, then its ledger line, queued for the box when on, would in shadow.</summary>
    private async Task<DeclineResult> QueueAsync(DeclineEntry entry, string text, bool live, DateOnly day, CancellationToken ct)
    {
        await store.EnsureFolderAsync($"{(live ? DeclineLedger.LinkedInFolder : DeclineLedger.WouldFolder)}/{day:yyyy-MM-dd}", ct);
        await store.WriteAsync(DeclineLedger.LinkedInText(day, entry.Id, live), TrackerCsvText.Encode(text + "\n"), ct);
        await AppendAsync(entry, live, ct);
        if (!live)
        {
            Would++;
            return new DeclineResult(DeclineOutcome.Would, "would queue for LinkedIn (shadow)", entry.Class);
        }
        Queued++;
        return new DeclineResult(DeclineOutcome.Queued, "queued for the box's LinkedIn lane", entry.Class);
    }

    /// <summary>
    /// A message the reply screen held red by a carried verdict or first-contact flags, handed here as class C: its first
    /// name from the display name and its role from a plain subject, else held; the pass's own decline file is written for
    /// the settling, then the gates. Answers the pass's log line.
    /// </summary>
    /// <param name="message">The message as read.</param>
    /// <param name="verdict">The screen's verdict.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<string> RedAsync(InboxMessage message, ScreenVerdict verdict, DateTimeOffset now, CancellationToken ct)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        string? first = DeclineRules.FirstNameOf(message.Name);
        string? role = DeclineRules.RoleOf(message.Subject);
        string? not = DeclineRules.Red(verdict.Check) ?? (first is null ? "no plain first name" : role is null ? "no plain role title in the subject" : null);
        if (not is not null || first is null || role is null)
        {
            Held++;
            return $"{at} no RED decline for {message.Id}: {not}\n";
        }
        var request = new DeclineRequest(DeclineClass.Red, role, first, verdict.Reason ?? "red")
        {
            Subject = ReplyDraft.ReplySubject(message.Subject), InReplyTo = message.MessageId, Thread = message.ThreadId, To = message.Address, Name = message.Name,
        };
        var result = await TryAsync(RedTarget(message.Id, request), now, ct);
        if (result.Outcome is not (DeclineOutcome.Held or DeclineOutcome.Already))
        {
            await store.EnsureFolderAsync(ReplyDraft.Folder, ct);
            await store.WriteAsync(DeclineRequest.Path(message.Id), TrackerCsvText.Encode(request.Json()), ct);
        }
        return $"{at} RED decline for {message.Id}: {result.Outcome.ToString().ToLowerInvariant()}, {result.Reason}{(on ? "" : " (REPLY_DECLINE shadow)")}\n";
    }

    /// <summary>A RED decline's message from its request's own fields.</summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="red">The pass's request.</param>
    public static DeclineTarget RedTarget(string id, DeclineRequest red) =>
        new(id, new ThreadReply(red.Thread, red.To, red.Subject, red.InReplyTo, red.InReplyTo), red.Name, red.Quote, red);
}
