// What the morning card is drawn from, its own file because reading the inputs and drawing the card are two jobs:
// TodayCardSource fills it, TodayCard draws it.
namespace JobHunt.Domain.Features.Card;

/// <summary>A call on his calendar as the card's Left for you reads it: when the event last changed, when it starts, and who is on it.</summary>
/// <param name="Updated">When the event was created or last changed (an accept changes it), Central.</param>
/// <param name="At">When it starts, Central.</param>
/// <param name="Attendees">The organizer's and attendees' addresses, his own left out.</param>
public sealed record TodayBooking(DateTime Updated, DateTime At, IReadOnlyList<string> Attendees);

/// <summary>Everything the morning card is drawn from, read off the share and the calendar before it is drawn.</summary>
/// <param name="At">When, in Central time.</param>
/// <param name="QueuePath">The newest real reply run's queue, from the share's root, or null when no run of the day wrote one.</param>
/// <param name="Queue">Its text.</param>
/// <param name="Drafts">Each draft the queue or the carried reads name that exists, by its path from the share's root.</param>
/// <param name="DoNotSend">The drafts with a DO-NOT-SEND note beside them.</param>
/// <param name="Gates">Each draft's .gate.md text, by the draft's path (TodayReplies.Gate reads it).</param>
/// <param name="Status">dispatch/STATUS.md.</param>
/// <param name="LeftForSteve">dispatch/LEFT-FOR-STEVE.md.</param>
/// <param name="Answered">dispatch/ANSWERED.md.</param>
/// <param name="Walls">dispatch/WALLS.md.</param>
/// <param name="Decision">dispatch/DECISION.md.</param>
/// <param name="EssaysPath">The day's APPLY-ESSAYS file, or null when the 6 AM run wrote none.</param>
/// <param name="Essays">Its text.</param>
/// <param name="Previous">TODAY.md as it stood before this card.</param>
/// <param name="Calls">The next 72 hours' calls, each with its must-answers line.</param>
/// <param name="Funnel">The week's funnel line (FunnelWeek), or empty when it was not read.</param>
/// <param name="Signal">The hiring signal's line, read from nightly/hiring-signal.md, or empty.</param>
public sealed record TodayInputs(
    DateTime At,
    string? QueuePath,
    string Queue,
    IReadOnlyDictionary<string, string> Drafts,
    IReadOnlySet<string> DoNotSend,
    IReadOnlyDictionary<string, string> Gates,
    string Status,
    string LeftForSteve,
    string Answered,
    string Walls,
    string Decision,
    string? EssaysPath,
    string Essays,
    string Previous,
    IReadOnlyList<string> Calls,
    string Funnel = "")
{
    /// <summary>The hiring signal's line, or empty.</summary>
    public string Signal { get; init; } = "";

    /// <summary>The day's networklog/sent file, the email reconnects the 6 AM pass sent, or empty.</summary>
    public string Reconnects { get; init; } = "";

    /// <summary>J:\UNBLOCK-LIST.md's text (TodayUnblock.FromList), empty when the file is not there; when it reads, it stands for the JOBS rows.</summary>
    public string UnblockList { get; init; } = string.Empty;

    /// <summary>The day's FOLLOWUP7 list (WeekFiles.ListPath, RULE 89), empty when the pass wrote none.</summary>
    public string FollowUps { get; init; } = string.Empty;

    /// <summary>The day before's cold follow-up ledger (ColdFollowUp.LedgerPath), empty when none was written.</summary>
    public string ColdFollowUps { get; init; } = string.Empty;

    /// <summary>The high-value roles only he can unblock (TodayUnblock), which lead the card.</summary>
    public IReadOnlyList<UnblockRow> Unblock { get; init; } = [];

    /// <summary>The card's first line (DarkCounts.Line): each sending lane's last day against its cap; UNKNOWN until it is read.</summary>
    public string SentYesterday { get; init; } = DarkCounts.Missing;

    /// <summary>The DARK lines of dispatch/NOT-WORKING.md (the watch's dark-lane alarm), which are the card's first lines.</summary>
    public IReadOnlyList<string> Dark { get; init; } = [];

    /// <summary>The last 72 hours of dispatch/CALL-CHANGES.md (TodayCallChanges.Recent), newest first, printed beside the DARK lines.</summary>
    public IReadOnlyList<string> CallChanges { get; init; } = [];

    /// <summary>The tracker's rows, which say when Steve last sent to the person a reply draft answers.</summary>
    public IReadOnlyList<string[]> Tracker { get; init; } = [];

    /// <summary>The 6 AM program's LinkedIn conversation reads (networklog/linkedin-inbox and its done folder), one file's text each.</summary>
    public IReadOnlyList<string> LinkedInThreads { get; init; } = [];

    /// <summary>The calls on his calendar from two days back to a month ahead, which close a Left for you item a booking has overtaken (TodayLeft).</summary>
    public IReadOnlyList<TodayBooking> Bookings { get; init; } = [];

    /// <summary>The reply drafts the last card listed, kept beside it (TodayDrafts.Path), or empty.</summary>
    public string Listed { get; init; } = "";

    /// <summary>The open lines of dispatch/NOT-WORKING.md, the first lines of the card (RULE 77 check 4).</summary>
    public IReadOnlyList<string> NotWorking { get; init; } = [];

    /// <summary>"Fixed, waiting on a run: ..." from dispatch/NOT-WORKING-waiting.md (TodayCard.WaitingLine), printed under the NOT WORKING lines, or null.</summary>
    public string? Waiting { get; init; }

    /// <summary>LinkedIn posting's status as the site answered it (TodayLinkedIn), or null when it was not read.</summary>
    public LinkedInPosting? LinkedIn { get; init; }

    /// <summary>The reply screen's lines of yesterday and today (TodayScreened.Path), for the card's closing tally, or empty.</summary>
    public string Screened { get; init; } = "";

    /// <summary>The health lines' sources (TodayHealth), or null when they were not read, which draws no health section.</summary>
    public HealthReads? Health { get; init; }

    /// <summary>dispatch/INTERVIEW-DAYS.txt as its days (TodayInterview), none when the file is not there.</summary>
    public NoEmailDays InterviewDays { get; init; } = NoEmailDays.None;

    /// <summary>The decided nos' sent lines of yesterday and today (TodayDeclines.Path), for the tally under the last block, or empty.</summary>
    public string Declines { get; init; } = "";
}
