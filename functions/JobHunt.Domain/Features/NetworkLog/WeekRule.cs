using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>What a week of silence on a thread comes to.</summary>
public enum WeekVerdict
{
    /// <summary>Quiet seven days and owed its one follow-up.</summary>
    Due,

    /// <summary>The newest message is under seven days old.</summary>
    NotYet,

    /// <summary>The person's newest message asks Steve something: a reply owed, the reply lane's.</summary>
    ReplyOwed,

    /// <summary>This silence already had its follow-up: never a follow-up to a follow-up.</summary>
    FollowedUp,

    /// <summary>RULE 25's ceiling: three of Steve's messages in the last 14 days with no answer after them.</summary>
    Ceiling,

    /// <summary>The person never wrote: a one-way thread, which the campaign and RULE 58 own.</summary>
    NeverAnswered,

    /// <summary>Steve's newest message closed the door: a polite no, a decline or a thank-you after a rejection.</summary>
    Closed,

    /// <summary>The person's newest message is a rejection.</summary>
    Rejected,

    /// <summary>No message from either side to read.</summary>
    Empty,
}

/// <summary>A thread's verdict, the newest human message's time, and the shape that made it due.</summary>
/// <param name="Verdict">What the silence comes to.</param>
/// <param name="Newest">The newest message from Steve or the person.</param>
/// <param name="Shape">"ours" when Steve wrote last, "theirs" when the person did and asked nothing; empty otherwise.</param>
public sealed record WeekRead(WeekVerdict Verdict, DateTimeOffset? Newest, string Shape);

/// <summary>
/// RULE 89 items 1 and 3 (in his words, "like Ben, you should follow up every message and email that is a week
/// old"): a thread is owed one follow-up when seven days have passed since its newest message and either Steve wrote
/// last, or the person wrote last and asked him nothing. A silence starts at the person's newest message and gets one
/// follow-up: two of Steve's messages after it, or a newest message of his that is already a follow-up, end it.
/// </summary>
public static partial class WeekRule
{
    /// <summary>The days of silence before a follow-up is owed.</summary>
    public const int Days = 7;

    /// <summary>RULE 25's window and ceiling: three unanswered touches in fourteen days; an exchange they answered is a conversation, not touches.</summary>
    public const int CeilingDays = 14;

    /// <summary>The most of Steve's messages in <see cref="CeilingDays"/>.</summary>
    public const int CeilingTouches = 3;

    /// <summary>The verdict for a thread's messages at a clock.</summary>
    /// <param name="messages">Every message of the thread or threads, any order.</param>
    /// <param name="now">The pass's clock.</param>
    public static WeekRead Read(IEnumerable<ThreadMessage> messages, DateTimeOffset now)
    {
        var human = messages.Where(m => Ours(m) || HumanSenderRule.IsHuman(m.From)).OrderBy(m => m.At).ToList();
        if (human.Count == 0)
        {
            return new WeekRead(WeekVerdict.Empty, null, string.Empty);
        }
        var newest = human[^1];
        if (now < newest.At.AddDays(Days))
        {
            return new WeekRead(WeekVerdict.NotYet, newest.At, string.Empty);
        }
        int lastTheirs = human.FindLastIndex(m => !Ours(m));
        if (lastTheirs < 0)
        {
            return new WeekRead(WeekVerdict.NeverAnswered, newest.At, string.Empty);
        }
        if (lastTheirs == human.Count - 1)
        {
            return Rejection(newest.Snippet) ? new WeekRead(WeekVerdict.Rejected, newest.At, string.Empty)
                : Asks(newest.Snippet) ? new WeekRead(WeekVerdict.ReplyOwed, newest.At, string.Empty)
                : new WeekRead(WeekVerdict.Due, newest.At, "theirs");
        }
        int ours = human.Count - 1 - lastTheirs;
        if (human.Skip(lastTheirs + 1).Count(m => m.At > now.AddDays(-CeilingDays)) >= CeilingTouches)
        {
            return new WeekRead(WeekVerdict.Ceiling, newest.At, string.Empty);
        }
        if (ours >= 2 || FollowUp(newest.Snippet))
        {
            return new WeekRead(WeekVerdict.FollowedUp, newest.At, string.Empty);
        }
        if (Decline(newest.Snippet) || (Thanks(newest.Snippet) && Rejection(human[lastTheirs].Snippet)))
        {
            return new WeekRead(WeekVerdict.Closed, newest.At, string.Empty);
        }
        if (Rejection(human[lastTheirs].Snippet))
        {
            return new WeekRead(WeekVerdict.Rejected, newest.At, string.Empty);
        }
        return new WeekRead(WeekVerdict.Due, newest.At, "ours");
    }

    /// <summary>The words the card and the list say for a verdict that is not due.</summary>
    public static string Reason(WeekVerdict verdict) => verdict switch
    {
        WeekVerdict.NotYet => "under 7 days",
        WeekVerdict.ReplyOwed => "their question is unanswered: a reply owed, the reply lane's",
        WeekVerdict.FollowedUp => "quiet after follow-up, no more touches",
        WeekVerdict.Ceiling => "RULE 25 ceiling: 3 touches in 14 days",
        WeekVerdict.NeverAnswered => "never answered: the campaign's or RULE 58's",
        WeekVerdict.Closed => "closed by Steve's last message (a no, a decline or a thank-you after a rejection)",
        WeekVerdict.Rejected => "rejection",
        WeekVerdict.Empty => "no messages read",
        _ => "due",
    };

    /// <summary>True when the message is Steve's: the SENT label or his address.</summary>
    public static bool Ours(ThreadMessage m) => m.Outbound || HumanSenderRule.IsSteve(m.From);

    /// <summary>
    /// True when the person's own words ask something: a question mark in them, read only above the quote of the
    /// message they answer ("On ... wrote:", a "&gt;" line, an "Original Message" or "From:" block) and with links taken out.
    /// </summary>
    public static bool Asks(string snippet)
    {
        string own = Quote().Split(snippet ?? string.Empty, 2)[0];
        return Url().Replace(own, string.Empty).Contains('?', StringComparison.Ordinal);
    }

    /// <summary>True when Steve's message is already a follow-up, whichever lane or template wrote it.</summary>
    public static bool FollowUp(string snippet) => FollowUpWords().IsMatch(snippet ?? string.Empty);

    /// <summary>True when Steve's message closes the door: a polite no, a decline or a pass.</summary>
    public static bool Decline(string snippet) => DeclineWords().IsMatch(snippet ?? string.Empty);

    /// <summary>True when a message reads as a rejection.</summary>
    public static bool Rejection(string snippet) => RejectionWords().IsMatch(snippet ?? string.Empty);

    private static bool Thanks(string snippet) => ThanksWords().IsMatch(snippet ?? string.Empty);

    [GeneratedRegex(@"\bOn .{0,120}?wrote:|(^|\n)\s*>|\s>\s|-{2,}\s*Original Message|(^|\n)\s*From:\s", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Quote();

    [GeneratedRegex(@"https?://\S+|www\.\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    [GeneratedRegex(@"following up|follow(ing)?[- ]up on|it has been a (week|few weeks)|it'?s been a (week|few weeks)|checking in|circling back|any status|have you given up|bump(ing)? this|is it a bad idea to stay in contact|have you already filled it|wanted to follow up", RegexOptions.IgnoreCase)]
    private static partial Regex FollowUpWords();

    [GeneratedRegex(@"not interested|i will pass|i'?ll pass|going to pass|only interested in (fully )?remote|below my range|sits below|not a (good )?fit for me|no longer interested|withdraw|not looking|keeping the door open|polite no|i am going to decline|i will decline", RegexOptions.IgnoreCase)]
    private static partial Regex DeclineWords();

    [GeneratedRegex(@"other candidates|not (be )?moving forward|decided to move forward with|decided to pursue|will not be moving|position has been filled|role has been filled|not to proceed|not selected|unable to offer|regret to inform|no longer under consideration", RegexOptions.IgnoreCase)]
    private static partial Regex RejectionWords();

    [GeneratedRegex(@"^\s*(\w+,\s*)?(thank you|thanks)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ThanksWords();
}
