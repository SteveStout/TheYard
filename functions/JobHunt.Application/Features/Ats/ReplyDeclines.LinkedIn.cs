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

    /// <summary>Queued for the box's LinkedIn sending lane this pass.</summary>
    public int Queued { get; private set; }

    /// <summary>The mode of a channel's nos.</summary>
    /// <param name="linkedIn">True for LinkedIn.</param>
    public bool OnFor(bool linkedIn) => linkedIn ? LinkedInOn : on;

    /// <summary>The text's version a ledger letter is sent in: P, R and H, and every LinkedIn no, POLITENO-v1; else DECLINE-v2.</summary>
    /// <param name="letter">The class's letter.</param>
    /// <param name="linkedIn">True for LinkedIn.</param>
    public static string VersionOf(string letter, bool linkedIn) => linkedIn || letter is "P" or "R" or "H" ? PoliteNo.Version : DeclineTemplate.Version;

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
            DeclineClass.Rate => DeclineRules.Rate(request, t.Text, await inputs.HourlyAsync(ct)),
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
