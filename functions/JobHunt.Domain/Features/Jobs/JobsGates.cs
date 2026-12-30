using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// One role the night's picker weighs: a posting the board scan read from the employer's own board tonight
/// (Confirmed "feed") or a requisition from a job alert (Confirmed "alert", which the jobs lane confirms on the
/// employer's board or leaves unconfirmed). Posted is the day the board says it went up, or the day it was first
/// seen when the board says nothing. The band is whole dollars a year, or null when none was published.
/// </summary>
/// <param name="Source">Where it came from: "feed:greenhouse", "alert:LinkedIn digest" and the like.</param>
/// <param name="Company">The company as its source names it.</param>
/// <param name="Title">The title as written.</param>
/// <param name="Url">The address the source gave.</param>
/// <param name="BoardKind">greenhouse, lever, ashby, or the alert's board.</param>
/// <param name="Posted">Posted, or first seen.</param>
/// <param name="Location">The location as written.</param>
/// <param name="RemoteStance">Remote, Hybrid, Onsite or Unknown.</param>
/// <param name="BandMax">The band's top a year, or null.</param>
/// <param name="Confirmed">feed or alert.</param>
/// <param name="Text">The description's text, empty for an alert.</param>
public sealed record Candidate(string Source, string Company, string Title, string Url, string BoardKind, DateOnly? Posted, string Location, string RemoteStance, int? BandMax, string Confirmed, string Text)
{
    /// <summary>The band's low end a year, or null.</summary>
    public int? BandMin { get; init; }

    /// <summary>The level the title names.</summary>
    public string Level => PostingLevel.Of(Title);

    /// <summary>The board's token for the company, for a posting the scan read; empty for an alert.</summary>
    public string BoardToken { get; init; } = "";

    /// <summary>The board's own id for the posting, for a posting the scan read; empty for an alert.</summary>
    public string PostingId { get; init; } = "";

    /// <summary>The board's country field as the scan kept it (Lever's country, Ashby's addressCountry); empty when the board has none.</summary>
    public string Country { get; init; } = "";
}

/// <summary>A candidate as the gates left it: the gate it failed (null when it passed) and what each gate read.</summary>
/// <param name="Candidate">The role.</param>
/// <param name="Failed">The gate it failed and the number, or null.</param>
/// <param name="BandFlag">PASS, FLAG, SKIP or NONE (PayFloor).</param>
/// <param name="Remote">What the remote gate read: remote, St. Louis hybrid 1 day, hybrid days unknown, or "hybrid: &lt;place&gt;", "onsite: &lt;place&gt;" or "not remote: &lt;place&gt;" (RULE 76).</param>
/// <param name="Stack">dotnet, azure, ai lead, or unread for an alert with no text.</param>
/// <param name="TrackerNote">The company's applications in 60 days by Count, or "no applications in 60 days".</param>
/// <param name="DaysOld">Days since posted or first seen.</param>
public sealed record Verdict(Candidate Candidate, string? Failed, string BandFlag, string Remote, string Stack, string TrackerNote, int DaysOld)
{
    /// <summary>The gates it passed, in one line, for the candidates file's WhyPassed column.</summary>
    public string WhyPassed => Failed is null ? $"{Remote}; {Candidate.Level}; {Stack}; band {BandFlag}; {DaysOld} days" : "";

    /// <summary>Why a role that passed cannot be READY and goes to NEEDS STEVE instead ("headline: 50 characters"), or empty.</summary>
    public string Hold => Failed is null ? ResumeHeadline.Hold(Candidate.Title) ?? "" : "";

    /// <summary>What the posting's application form asks that no bank answers (FormNotes), empty when nothing or when unread.</summary>
    public string Form { get; init; } = "";

    /// <summary>Where the role was first discovered (DiscoverySources), set by the picker; empty until it is.</summary>
    public string DiscoverySource { get; init; } = "";
}

/// <summary>
/// The night's deterministic gates (PROMPT-JOBHUNT-NIGHTLY-JOBS rung 3 and decisions D5 to D9), in code so the model
/// only judges: not a staffing firm placing an unnamed client and not a former employer; a role in the US, remote or
/// not (RULE 76: hybrid and onsite are in, remote is negotiated once a human is on the other side), and never one
/// abroad or remote only in named states that leave Missouri out; posted or first seen 21
/// days ago or less; an engineering title and no other function's (RoleTitle, the one title test the pounce and
/// the 6 AM apply builder read too); Principal, Staff, Lead, Architect, an engineering Manager or Director (a plain Senior only
/// with a band topping PayFloor.Pass); a band whose top is under PayFloor.Flag skipped with its number; a stack
/// that touches C#, .NET or Azure, or an AI-native lead role; not applied to the same role; and under RULE 50's
/// three applications a company in 60 days. Ahead of them all, a company, a name it includes or a posting BLACKLIST.md
/// blocks fails with the row's date. Every failure names its gate, so nothing is dropped unseen.
/// </summary>
public static partial class JobsGates
{
    /// <summary>The oldest a role may be, in days since posted or first seen.</summary>
    public const int MaxDays = 21;

    /// <summary>The levels that pass on the title alone.</summary>
    public static readonly IReadOnlyList<string> Levels = [PostingLevel.Principal, PostingLevel.Staff, PostingLevel.Lead, PostingLevel.Architect, PostingLevel.Manager, PostingLevel.Director];

    /// <summary>Every gate in order, BLACKLIST.md's first; the first failure is the one written.</summary>
    /// <param name="c">The role.</param>
    /// <param name="master">The tracker's rows.</param>
    /// <param name="list">RULE 50's do-not-apply list.</param>
    /// <param name="today">The Central day.</param>
    /// <param name="blacklist">BLACKLIST.md's rows, or null for none.</param>
    public static Verdict Judge(Candidate c, IReadOnlyList<string[]> master, IReadOnlyList<DoNotApply> list, DateOnly today, Blacklist? blacklist = null)
    {
        int days = c.Posted is { } posted ? Math.Max(0, today.DayNumber - posted.DayNumber) : 0;
        string flag = PayFloor.Judge(c.BandMax);
        string remote = RemoteRead(c);
        string stack = StackRead(c);
        var applications = master.Where(TrackerRows.IsApplication).ToList();
        var recent = ApplicationCap.Applications(c.Company, master, today);
        string note = recent.Count == 0 ? "no applications in 60 days" : $"{recent.Count} in 60 days (Counts {string.Join(", ", recent.Select(r => r.Count))})";
        string? failed = blacklist?.Hit(c.Company, url: c.Url) is { } row ? row.Reason
            : Staffing().IsMatch(c.Company) ? "staffing firm placing an unnamed client"
            : FormerEmployers.Of(c.Company, null) is not null ? "former employer"
            : LocationFailure(remote, c.Location, c.Text, c.Country) is { } place ? place
            : days > MaxDays ? $"posted {days} days ago"
            : RoleTitle.Failure(c.Title)
            ?? LevelFailure(c)
            ?? (flag == "SKIP" ? $"band tops at ${c.BandMax!.Value.ToString("N0", CultureInfo.InvariantCulture)}, under ${PayFloor.Flag.ToString("N0", CultureInfo.InvariantCulture)}" : null)
            ?? (stack == "none" ? "stack names no C#, .NET or Azure and is not an AI-native lead role" : null)
            ?? Applied(c, applications)
            ?? (ApplicationCap.Check(c.Company, master, list, today) is { Allowed: false } cap ? "RULE 50: " + cap.Why : null);
        return new Verdict(c, failed, flag, remote, stack, note, days);
    }

    /// <summary>
    /// The picker's key for one role: the company's letters and digits, the title's base and its level, so a role
    /// listed twice (two cities, a board and an alert) is one role. The pounce's duplicate check reads the same key.
    /// </summary>
    public static string Same(Candidate c) =>
        new string([.. c.Company.ToLowerInvariant().Where(char.IsLetterOrDigit)]) + "|" + PostingLevel.Base(c.Title) + "|" + c.Level;

    /// <summary>The remote read, and the failure, of a posting whose text names the states a hire must live in, Missouri not among them.</summary>
    public const string NamedStates = "not remote: remote only in named states, Missouri not among them: ";

    /// <summary>
    /// The remote read of a bare country whose posting, read in full, never says remote. The gate fails it "not remote"
    /// with the location it read, because the apply lane takes a doubt as a skip and a row it cannot submit is not READY.
    /// </summary>
    public const string CountryOnly = "country only, remote unsaid";

    /// <summary>
    /// What the remote gate reads (D7). A text that names five or more states a hire must live in, after a cue such as
    /// "reside in" or "following states", and leaves Missouri out fails wherever the location points; a location that
    /// is only a country, on a posting whose stance is not Remote and whose title and text never say remote, reads as
    /// country only once the text has been read, and as remote on a first pass with no text.
    /// </summary>
    public static string RemoteRead(Candidate c)
    {
        string where = c.Location ?? string.Empty;
        if (StatesWithoutMissouri(c.Text) is { } states)
        {
            return NamedStates + states;
        }
        bool stl = StLouis().IsMatch(where);
        bool oneDay = OneDay().IsMatch(c.Text) || OneDay().IsMatch(where);
        if (c.RemoteStance != "Remote" && Country().IsMatch(where.Trim()) && !RemoteWord().IsMatch(where) && c.Text.Length > 0 && !SaysRemote().IsMatch(c.Title + " " + c.Text))
        {
            return CountryOnly;
        }
        if (c.RemoteStance == "Remote" || RemoteWord().IsMatch(where) || Country().IsMatch(where.Trim()) || RemoteWord().IsMatch(c.Title))
        {
            return "remote";
        }
        if (stl)
        {
            return oneDay ? "St. Louis hybrid, 1 day" : "hybrid, days unknown";
        }
        string at = where.Trim().Length > 0 ? ": " + where.Trim() : "";
        return c.RemoteStance switch
        {
            "Hybrid" => "hybrid" + at,
            "Onsite" => "onsite" + at,
            _ => "not remote" + at,
        };
    }

    /// <summary>
    /// The state codes, comma separated, when the text names five or more US states in one run with a cue in the 200
    /// characters before it and Missouri is not one of them; else null. A code may carry a footnote star ("*IL"), as
    /// the board's own text of NinjaOne's postings writes one.
    /// </summary>
    public static string? StatesWithoutMissouri(string text)
    {
        foreach (Match run in StateRun().Matches(text ?? string.Empty))
        {
            var codes = StateCode().Matches(run.Value).Select(m => m.Value).ToList();
            if (codes.Count >= 5 && codes.All(UsPlace.States.Contains) && !codes.Contains("MO") && StateCue().IsMatch(text![Math.Max(0, run.Index - 200)..run.Index]))
            {
                return string.Join(", ", codes);
            }
        }
        return null;
    }

    /// <summary>What the stack gate reads: dotnet, azure, ai lead, unread (an alert with no text) or none.</summary>
    public static string StackRead(Candidate c)
    {
        string text = c.Title + " " + c.Text;
        if (DotNet().IsMatch(text)) { return "dotnet"; }
        if (Azure().IsMatch(text)) { return "azure"; }
        if (Ai().IsMatch(text) && Levels.Contains(c.Level)) { return "ai lead"; }
        return c.Text.Length == 0 ? "unread" : "none";
    }

    /// <summary>The level gate's failure for a Senior row with no band: the night's picker reads its text before it lets this stand.</summary>
    public const string SeniorNoBand = "senior, no band";

    /// <summary>
    /// The candidate with its description, and, for a Senior row whose board published no band, the band its text
    /// writes (PostingBand). Every other row keeps its band as the board gave it.
    /// </summary>
    /// <param name="c">The candidate.</param>
    /// <param name="text">The description's text.</param>
    public static Candidate WithText(Candidate c, string text) =>
        c.BandMax is null && c.Level == PostingLevel.Senior && PostingBand.FromText(text) is { } band
            ? c with { Text = text, BandMax = band.Max, BandMin = band.Min }
            : c with { Text = text };

    private static string? LevelFailure(Candidate c) => c.Level switch
    {
        PostingLevel.Manager or PostingLevel.Director when !Engineering().IsMatch(c.Title) => $"level {c.Level}, not an engineering title",
        var level when Levels.Contains(level) => null,
        PostingLevel.Senior when c.BandMax is null => SeniorNoBand,
        PostingLevel.Senior when c.BandMax < PayFloor.Pass => $"senior, band tops at ${c.BandMax.Value.ToString("N0", CultureInfo.InvariantCulture)}",
        PostingLevel.Senior => null,
        var level => $"level {level}",
    };

    private static string? Applied(Candidate c, List<string[]> applications)
    {
        var row = applications.FirstOrDefault(r => ApplicationCap.Same(r[2], c.Company)
            && (r[6].Contains(c.Title, StringComparison.OrdinalIgnoreCase) || (c.Url.Length > 0 && r[6].Contains(c.Url, StringComparison.OrdinalIgnoreCase))));
        return row is null ? null : $"applied already, Count {row[0]}";
    }

    [GeneratedRegex(@"\b(staffing|recruit(ing|ment|ers)?|talent (solutions|marketplace|partners)|kforce|tecla|yourcode|robert half|teksystems|insight global|randstad|apex systems|motion recruitment|jobot|cybercoders|toptal|actalent|aerotek|experis|manpower|lensa)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Staffing();

    [GeneratedRegex(@"\b(st\.? ?louis|saint louis|stl|clayton|chesterfield|creve coeur|maryland heights|town and country|berkeley, mo|o'fallon, mo|st\.? charles)\b|\b63\d{3}\b", RegexOptions.IgnoreCase)]
    private static partial Regex StLouis();

    [GeneratedRegex(@"\b(1|one) day (a|per) week\b|\bonce a week\b|\b1 day in office\b", RegexOptions.IgnoreCase)]
    private static partial Regex OneDay();

    [GeneratedRegex(@"(?<![A-Za-z])(remote|anywhere)(?![A-Za-z])", RegexOptions.IgnoreCase)]
    private static partial Regex RemoteWord();

    [GeneratedRegex(@"^(United States( of America)?|US|USA|U\.S\.|Anywhere in (the )?(US|USA|United States))$", RegexOptions.IgnoreCase)]
    private static partial Regex Country();

    [GeneratedRegex(@"\bremote\b|\bwork from home\b|\bwork from anywhere\b|\bdistributed team\b|\bfully distributed\b", RegexOptions.IgnoreCase)]
    private static partial Regex SaysRemote();

    [GeneratedRegex(@"\b[A-Z]{2}\b(?:\s*,\s*(?:and\s+)?|\s+and\s+)(?:\*?\b[A-Z]{2}\b(?:\s*,\s*(?:and\s+)?|\s+and\s+)){3,}\*?\b[A-Z]{2}\b")]
    private static partial Regex StateRun();

    [GeneratedRegex(@"\b[A-Z]{2}\b")]
    private static partial Regex StateCode();

    [GeneratedRegex(@"resid|located|locat|eligible|following states|states?:|hire in|work from|based in|live in", RegexOptions.IgnoreCase)]
    private static partial Regex StateCue();

    [GeneratedRegex(@"(?<![A-Za-z])(C#|\.NET|dotnet|ASP\.NET|C Sharp)(?![A-Za-z])", RegexOptions.IgnoreCase)]
    private static partial Regex DotNet();

    [GeneratedRegex(@"\bAzure\b", RegexOptions.IgnoreCase)]
    private static partial Regex Azure();

    [GeneratedRegex(@"\b(AI|ML|LLMs?|(?i:agentic|generative|machine learning))\b")]
    private static partial Regex Ai();

    [GeneratedRegex(@"\b(engineering|software|development|technology|platform|technical)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Engineering();
}
