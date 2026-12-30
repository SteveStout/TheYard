// The releases route's answer as GateBoard builds it (ADR: The factory page leads with the gates). The wire is
// snake_case under these names. It carries versions, times, results and run ids, which are public for every release
// and every stop, and never a lane, a title or a note.
namespace TheYard.Domain.Features.Factory;

/// <summary>The answer: the gates, the counts, the squares, a page of release cards, the stops, the review and the ratchet.</summary>
/// <param name="AsOf">When it was built.</param>
/// <param name="Live">The release this process serves, with its commit, which its own card cannot name.</param>
/// <param name="Gates">The gates, in the file's order.</param>
/// <param name="Counts">How many releases, and how many carry each kind of proof.</param>
/// <param name="Squares">A letter a release, oldest first: r record and run, o own record only, f a failed test, n no record.</param>
/// <param name="Rows">The page of cards asked for, newest first.</param>
/// <param name="More">True when older cards remain.</param>
/// <param name="Release">The card ?release= names; null when it names none or none is kept.</param>
/// <param name="Stops">The stopped runs.</param>
/// <param name="Stop">The stopped run ?run= names; null when it names none the list holds.</param>
/// <param name="Next">The release that later took the number ?run='s stop tried to take; null when none did.</param>
/// <param name="Review">CodeRabbit's misses and findings.</param>
/// <param name="Ratchet">The fifteen numbers since the ratchet started.</param>
/// <param name="Pages">The every-page reading; null before the first sweep.</param>
public sealed record GateReleasesView(
    DateTimeOffset AsOf, GateLive Live, IReadOnlyList<GateRow> Gates, GateCounts Counts, string Squares, IReadOnlyList<GateCard> Rows, bool More,
    GateCard? Release, GateStops Stops, GateStop? Stop, string? Next, GateReviewView Review, GateRatchetView Ratchet, GatePages? Pages);

/// <summary>The release this process serves.</summary>
/// <param name="Version">Its version.</param>
/// <param name="Commit">Its short commit.</param>
public sealed record GateLive(string Version, string Commit);

/// <summary>How many releases, and how many carry each kind of proof.</summary>
/// <param name="Releases">Releases from the first card.</param>
/// <param name="First">The first card's version.</param>
/// <param name="WithRecord">Releases with a record of their own.</param>
/// <param name="WithRun">Releases whose record names its gate run.</param>
/// <param name="Failed">The releases whose record shows a failed test.</param>
/// <param name="Carried">Releases whose Cosmos DB passes were carried from an earlier one.</param>
/// <param name="Attested">Releases GitHub answered a signed proof for.</param>
/// <param name="FirstRun">The first release whose record names its run; null when none does.</param>
/// <param name="FirstSigned">The first release whose CI on main makes a signed proof of its record; null when none does yet.</param>
public sealed record GateCounts(int Releases, string? First, int WithRecord, int WithRun, IReadOnlyList<string> Failed, int Carried, int Attested, string? FirstRun, string? FirstSigned);

/// <summary>The stopped runs: how many, since when, per job, week by week, and the newest.</summary>
/// <param name="Count">Stopped runs kept.</param>
/// <param name="Since">When the oldest was pushed; null with none.</param>
/// <param name="ByJob">Stops a failed job names, by gate.yml job, a browser half counted as its job once a run; a run can name more than one job.</param>
/// <param name="Unnamed">Stops whose log names no job.</param>
/// <param name="Weeks">Stops a Monday-started Central week, oldest first, every week from the first to the newest.</param>
/// <param name="Latest">The six newest.</param>
public sealed record GateStops(int Count, DateTimeOffset? Since, IReadOnlyDictionary<string, int> ByJob, int Unnamed, IReadOnlyList<GateWeek> Weeks, IReadOnlyList<GateStop> Latest);

/// <summary>A count for one week.</summary>
/// <param name="Week">Its Monday, YYYY-MM-DD.</param>
/// <param name="Count">The count.</param>
public sealed record GateWeek(string Week, int Count);

/// <summary>CodeRabbit week by week, misses included, and what it found.</summary>
/// <param name="Weeks">A Monday-started week each, oldest first.</param>
/// <param name="Reviewed">Versions it reviewed.</param>
/// <param name="RateLimited">Versions it was rate limited on.</param>
/// <param name="NotInTime">Versions with no review in time.</param>
/// <param name="Critical">Critical findings in all.</param>
/// <param name="Major">Major findings in all.</param>
/// <param name="Minor">Minor findings in all.</param>
/// <param name="Trivial">Trivial findings in all.</param>
/// <param name="Tracked">Rows where fixed and answered were tracked.</param>
/// <param name="Fixed">Findings fixed on those rows.</param>
/// <param name="Wrong">Findings answered as wrong on those rows.</param>
/// <param name="Held">Versions a critical finding held.</param>
public sealed record GateReviewView(
    IReadOnlyList<GateReviewWeek> Weeks, int Reviewed, int RateLimited, int NotInTime, int Critical, int Major, int Minor, int Trivial, int Tracked, int Fixed, int Wrong, int Held);

/// <summary>One week of CodeRabbit.</summary>
/// <param name="Week">Its Monday, YYYY-MM-DD.</param>
/// <param name="Reviewed">Versions reviewed.</param>
/// <param name="RateLimited">Versions rate limited.</param>
/// <param name="NotInTime">Versions with no review in time.</param>
public sealed record GateReviewWeek(string Week, int Reviewed, int RateLimited, int NotInTime);

/// <summary>The ratchet's numbers from its first version to now.</summary>
/// <param name="First">Its first version.</param>
/// <param name="FirstDate">That version's day.</param>
/// <param name="Now">The newest version measured.</param>
/// <param name="InARow">Releases since the last one where a number got worse, that one not counted.</param>
/// <param name="Numbers">Each number: its first and newest reading and a line of readings for the drawing.</param>
public sealed record GateRatchetView(string? First, string? FirstDate, string? Now, int InARow, IReadOnlyList<GateNumber> Numbers);

/// <summary>One of the ratchet's numbers.</summary>
/// <param name="Key">Its key in the history.</param>
/// <param name="First">Its reading at the ratchet's first version.</param>
/// <param name="Now">Its newest reading.</param>
/// <param name="Rises">Times it got worse from one release to the next.</param>
/// <param name="LastRise">The last release where it got worse; null when it never did.</param>
/// <param name="Line">Up to <see cref="GateBoard.LinePoints"/> readings, evenly spaced, oldest first.</param>
public sealed record GateNumber(string Key, double First, double Now, int Rises, string? LastRise, IReadOnlyList<double> Line);

/// <summary>The every-page reading this process last took.</summary>
/// <param name="Up">Addresses that answered.</param>
/// <param name="Checked">Addresses checked.</param>
/// <param name="At">When the sweep finished.</param>
public sealed record GatePages(int Up, int Checked, DateTimeOffset At);
