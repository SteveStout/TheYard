// What the gate's files say about every release and every stop, as GateBoard reads them (ADR: The factory page leads
// with the gates): the gates as data/gates.json lists them, a card a release as data/gate-cards.json keeps it, the
// stopped runs of data/gate-reds.json without their lanes, CodeRabbit's rows and the quality history's numbers. A lane's
// name has no field here, so it cannot reach the page.
namespace TheYard.Domain.Features.Factory;

/// <summary>One gate, a row of data/gates.json.</summary>
/// <param name="Id">Its key.</param>
/// <param name="Name">What the page calls it.</param>
/// <param name="Checks">One line on what it checks.</param>
/// <param name="FromKind">Where its result comes from: verdict, job, after landing, not logged or none.</param>
/// <param name="Jobs">The gate.yml jobs it owns.</param>
/// <param name="Keys">The gate.yml verdict keys it owns.</param>
/// <param name="Reading">How its station reads a release: tests, cop, ratchet, review, pages, author, landed or none.</param>
/// <param name="Count">The suites a tests reading counts.</param>
/// <param name="Unit">What a tests reading counts in: tests or specs.</param>
/// <param name="Aside">A tests reading's second line when it shows no time.</param>
/// <param name="Stops">What the Gates tab says in place of a count, for a gate with no job of its own; null for a count.</param>
/// <param name="Line">Its place on the Live tab's station line; null when it is not on it.</param>
/// <param name="Tab">Its place on the Gates tab, 0 for the one marked P; null when it is not on it.</param>
/// <param name="Record">Its decision record's slug.</param>
/// <param name="Since">The first version that had it; null when the repository proves none.</param>
/// <param name="Retired">The version it retired; null while it runs.</param>
/// <param name="Items">The lines it owns on a release's report card.</param>
public sealed record GateRow(
    string Id, string Name, string Checks, string FromKind, IReadOnlyList<string> Jobs, IReadOnlyList<string> Keys, string Reading,
    IReadOnlyList<string> Count, string? Unit, string? Aside, string? Stops, int? Line, int? Tab, string Record, string? Since,
    string? Retired, IReadOnlyList<GateItem> Items);

/// <summary>One line of a release's report card, owned by a gate.</summary>
/// <param name="At">Its place on the card.</param>
/// <param name="Name">What the card calls it.</param>
/// <param name="Note">Its second line; empty for none.</param>
/// <param name="Checks">The record's checks it reads, by name; empty when it reads a suite or another reading.</param>
/// <param name="Suite">The record's suite it reads; null when it reads none.</param>
/// <param name="Reads">ratchet, review or coverage for a line read from beside the record; null for a check or a suite.</param>
public sealed record GateItem(int At, string Name, string Note, IReadOnlyList<string> Checks, string? Suite, string? Reads);

/// <summary>One release's gate card, a row of data/gate-cards.json.</summary>
/// <param name="Version">The release.</param>
/// <param name="Commit">Its commit; null until the next release names it.</param>
/// <param name="RunId">Its gate run; null before runs were recorded.</param>
/// <param name="RanAt">When its record was written; null when it has none.</param>
/// <param name="GateSeconds">The gate's seconds; null when not recorded.</param>
/// <param name="Checks">The checks its record holds; null when it has no record of its own.</param>
/// <param name="Suites">The suites its record holds; null when it has no record of its own.</param>
/// <param name="RecordSha256">Its record's sha256; null when it has none.</param>
/// <param name="Review">CodeRabbit's word; null when the log holds none.</param>
/// <param name="Ratchet">How many quality numbers held; null before the ratchet.</param>
/// <param name="Coverage">Coverage after landing; null until CI on main has read it.</param>
/// <param name="Attested">True when GitHub answered for a signed proof, false where none was made, null while not answered.</param>
public sealed record GateCard(
    string Version, string? Commit, long? RunId, DateTimeOffset? RanAt, int? GateSeconds, IReadOnlyList<GateCheck>? Checks,
    IReadOnlyList<GateSuite>? Suites, string? RecordSha256, GateReview? Review, GateRatchet? Ratchet, GateCoverage? Coverage, bool? Attested)
{
    /// <summary>True when the release carries a record of its own.</summary>
    public bool HasRecord => Suites is not null;

    /// <summary>True when its record shows a failed test or a failed check.</summary>
    public bool Failed => (Suites ?? []).Any(suite => suite.Failed > 0) || (Checks ?? []).Any(check => !check.Passed);
}

/// <summary>One check a record holds.</summary>
/// <param name="Name">Its name in the record.</param>
/// <param name="Passed">True when it passed.</param>
/// <param name="Seconds">Its seconds; null when not kept.</param>
public sealed record GateCheck(string Name, bool Passed, int? Seconds);

/// <summary>One suite a record holds.</summary>
/// <param name="Id">Its id in the record.</param>
/// <param name="Passed">Tests that passed.</param>
/// <param name="Failed">Tests that failed.</param>
/// <param name="Seconds">Its seconds; null when not kept.</param>
/// <param name="Carried">The release whose gate ran it, when this one carried it; null when this gate ran it.</param>
public sealed record GateSuite(string Id, int Passed, int Failed, int? Seconds, string? Carried);

/// <summary>CodeRabbit's word on a release and what it found.</summary>
/// <param name="Said">reviewed, rate limited or not reviewed.</param>
/// <param name="Critical">Critical findings.</param>
/// <param name="Major">Major findings.</param>
/// <param name="Minor">Minor findings.</param>
/// <param name="Trivial">Trivial findings.</param>
public sealed record GateReview(string Said, int Critical, int Major, int Minor, int Trivial);

/// <summary>How many of the ratchet's numbers a release held against the reading before it.</summary>
/// <param name="Held">Numbers that held.</param>
/// <param name="Of">Numbers measured.</param>
public sealed record GateRatchet(int Held, int Of);

/// <summary>Line and branch coverage from CI on main after a release landed.</summary>
/// <param name="Lines">Per cent of lines.</param>
/// <param name="Branches">Per cent of branches.</param>
public sealed record GateCoverage(double Lines, double Branches);

/// <summary>A gate run that stopped a version, without its lane or its commit.</summary>
/// <param name="Run">The gate run id.</param>
/// <param name="Version">The version the run tried to take.</param>
/// <param name="At">When its branch was pushed.</param>
/// <param name="Failed">The jobs the log names as failed; empty when it names none.</param>
public sealed record GateStop(long Run, string Version, DateTimeOffset At, IReadOnlyList<string> Failed);

/// <summary>One row of CodeRabbit's log.</summary>
/// <param name="Version">The version it reviewed or missed.</param>
/// <param name="At">When the row was written.</param>
/// <param name="Said">reviewed, rate limited or not reviewed.</param>
/// <param name="Critical">Critical findings.</param>
/// <param name="Major">Major findings.</param>
/// <param name="Minor">Minor findings.</param>
/// <param name="Trivial">Trivial findings.</param>
/// <param name="Fixed">Findings fixed, on the rows where it was tracked; null elsewhere.</param>
/// <param name="Wrong">Findings answered as wrong, on the rows where it was tracked; null elsewhere.</param>
public sealed record GateReviewRow(string Version, DateTimeOffset At, string Said, int Critical, int Major, int Minor, int Trivial, int? Fixed, int? Wrong);

/// <summary>One measured reading of the quality history.</summary>
/// <param name="Version">The version measured.</param>
/// <param name="Date">Its day, YYYY-MM-DD.</param>
/// <param name="Numbers">The ratchet's numbers by key.</param>
public sealed record GateQualityRow(string Version, string Date, IReadOnlyDictionary<string, double> Numbers);

/// <summary>What the gate's files hold, the board's whole input.</summary>
/// <param name="Gates">The gates, in the file's order.</param>
/// <param name="Cards">A card a release, oldest first.</param>
/// <param name="Stops">The stopped runs, newest first.</param>
/// <param name="Reviews">CodeRabbit's rows, oldest first.</param>
/// <param name="Quality">The quality history's measured readings from the ratchet's first version, oldest first.</param>
public sealed record GateFiles(IReadOnlyList<GateRow> Gates, IReadOnlyList<GateCard> Cards, IReadOnlyList<GateStop> Stops, IReadOnlyList<GateReviewRow> Reviews, IReadOnlyList<GateQualityRow> Quality)
{
    /// <summary>Nothing read: every list empty.</summary>
    public static GateFiles Empty { get; } = new([], [], [], [], []);
}
