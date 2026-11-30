namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The outcomes pass's three lookups, the same rows Seeds/outcomes-seed.sql writes with the same fixed ids (a test holds
/// the two equal): how far an opportunity got, how it ended, and why, with the cue words a quote must hold before a
/// reason of that code is admitted. A model may name a code from here and nothing else.
/// </summary>
public static class OutcomeCodes
{
    /// <summary>The stages, furthest last.</summary>
    public static readonly IReadOnlyList<StageCode> Stages =
    [
        new(1, "CONTACT_ONLY", "Contact only, no application"),
        new(2, "APPLIED", "Applied"),
        new(3, "RECRUITER_SCREEN_BOOKED", "Recruiter screen booked"),
        new(4, "RECRUITER_SCREEN_HELD", "Recruiter screen held"),
        new(5, "HIRING_MANAGER_ROUND", "Hiring manager round"),
        new(6, "PANEL_OR_TECHNICAL_ROUND", "Panel or technical round"),
        new(7, "FINAL_ROUND", "Final round"),
        new(8, "OFFER", "Offer"),
    ];

    /// <summary>The outcomes; every one but OPEN is closed.</summary>
    public static readonly IReadOnlyList<OutcomeCode> Outcomes =
    [
        new(1, "OPEN", "Open", false),
        new(2, "PULLED_BY_THEM", "Pulled by them", true),
        new(3, "REJECTED", "Rejected", true),
        new(4, "STEVE_WITHDREW", "Steve withdrew", true),
        new(5, "WENT_SILENT", "Went silent", true),
        new(6, "OFFER", "Offer", true),
    ];

    /// <summary>The reasons, each with its category and its cues.</summary>
    public static readonly IReadOnlyList<ReasonCode> Reasons =
    [
        new(1, "FILLED_INTERNAL", "Them", "Filled by an internal candidate", ["internal"]),
        new(2, "FILLED_EXTERNAL", "Them", "Filled by another candidate", ["filled", "another candidate", "accepted", "offer"]),
        new(3, "HEADCOUNT_FROZEN", "Them", "Headcount frozen or on hold", ["freeze", "frozen", "hold", "paused", "headcount"]),
        new(4, "ROLE_CANCELED", "Them", "Role cancelled or closed", ["cancel", "closed", "no longer"]),
        new(5, "RESTRUCTURE_OR_LAYOFF", "Them", "Restructure or layoff", ["restructur", "layoff", "laid off", "reorg"]),
        new(6, "WENT_SILENT", "Them", "Went silent", []),
        new(7, "REJECTED_NO_REASON", "Them", "Rejected with no reason given", []),
        new(8, "UNICORN_POSTING", "Them", "A posting no one could fill", []),
        new(9, "PAY_BELOW_FLOOR", "Fit", "Pay below the floor", ["salary", "pay", "compensation", "budget", "range"]),
        new(10, "NOT_REMOTE", "Fit", "Not remote", ["remote", "onsite", "on-site", "hybrid", "relocat"]),
        new(11, "ASSESSMENT_FIRST", "Fit", "An assessment before any human", ["assessment", "test", "take-home", "coding challenge"]),
        new(12, "DOWNLEVELED", "Fit", "Downleveled", ["level", "senior", "title"]),
        new(13, "STEVE_WITHDREW", "Steve", "Steve withdrew", []),
        new(14, "OTHER_STATED", "Any", "Another stated reason, in the quote", []),
    ];

    /// <summary>The reasons only code writes, from a rule over the tracker: a model line naming one is refused.</summary>
    public static readonly IReadOnlySet<string> CodeOnly = new HashSet<string>(StringComparer.Ordinal) { "WENT_SILENT", "REJECTED_NO_REASON", "STEVE_WITHDREW" };

    /// <summary>The reasons no writer in the pass produces: a judgment about a posting, not a reason anyone stated.</summary>
    public static readonly IReadOnlySet<string> NoWriter = new HashSet<string>(StringComparer.Ordinal) { "UNICORN_POSTING" };

    /// <summary>The stage of a code, or null.</summary>
    public static StageCode? Stage(string? code) => Stages.FirstOrDefault(s => s.Code == code);

    /// <summary>The stage of an id; the first stage for an unknown id.</summary>
    public static StageCode Stage(int id) => Stages.FirstOrDefault(s => s.Id == id) ?? Stages[0];

    /// <summary>The outcome of a code, or null.</summary>
    public static OutcomeCode? Outcome(string? code) => Outcomes.FirstOrDefault(o => o.Code == code);

    /// <summary>The reason of a code, or null.</summary>
    public static ReasonCode? Reason(string? code) => Reasons.FirstOrDefault(r => r.Code == code);

    /// <summary>
    /// True when the quote holds at least one of the code's cues, case-insensitively; a code with no cues (OTHER_STATED)
    /// takes any quote. A cue is the start of a word, so "cancel" finds "cancelled" and "restructur" finds "restructuring".
    /// </summary>
    public static bool HasCue(ReasonCode reason, string quote)
    {
        if (reason.Cues.Count == 0)
        {
            return true;
        }
        string text = (quote ?? string.Empty).ToLowerInvariant();
        return reason.Cues.Any(cue => System.Text.RegularExpressions.Regex.IsMatch(text, @"(^|[^\p{L}])" + System.Text.RegularExpressions.Regex.Escape(cue), System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(100)));
    }
}

/// <summary>One stage: its fixed id, its code and its name; the id is also its order.</summary>
public sealed record StageCode(int Id, string Code, string Name);

/// <summary>One outcome: its fixed id, its code, its label and whether it ends the opportunity.</summary>
public sealed record OutcomeCode(int Id, string Code, string Label, bool IsClosed);

/// <summary>One reason: its fixed id, its code, its category (Them, Steve, Fit, Any), its label and its cues.</summary>
public sealed record ReasonCode(int Id, string Code, string Category, string Label, IReadOnlyList<string> Cues);

/// <summary>Where the outcomes pass keeps its files on the share: a few larger files, never one file a row.</summary>
public static class OutcomePaths
{
    /// <summary>The pass's folder.</summary>
    public const string Folder = "outcomes";

    /// <summary>Worklists the model reads, one pair a worklist call.</summary>
    public const string Worklist = "outcomes/worklist";

    /// <summary>Worklists a model step has answered.</summary>
    public const string Answered = "outcomes/worklist/answered";

    /// <summary>Lines a model wrote, waiting for the ingest.</summary>
    public const string Inbox = "outcomes/inbox";

    /// <summary>Inbox files the ingest read.</summary>
    public const string Merged = "outcomes/merged";

    /// <summary>Inbox files with no line that read.</summary>
    public const string Rejected = "outcomes/rejected";

    /// <summary>One line a call.</summary>
    public const string Log = "outcomes/outcomes.log";

    /// <summary>Company keys joined by prefix or alias.</summary>
    public const string Merges = "outcomes/merges.tsv";

    /// <summary>What a shadow plan would write.</summary>
    public const string Shadow = "outcomes/plan-shadow.tsv";

    /// <summary>The numbers any chat reads in one call.</summary>
    public const string Stats = "outcomes/OUTCOME-STATS.md";
}
