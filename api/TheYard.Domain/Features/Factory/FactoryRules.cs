// The rule of what a box reading may carry (ADR: A lane is private until it is marked public, decisions 3 and 4):
// the box agent builds a fixed list of fields for each public lane, and this ring takes only those, each held to
// its length and its characters. A lane whose key or title breaks the rule is dropped whole; a field the rule does
// not name never gets here, because the wire has no place for it.
using System.Text.RegularExpressions;

namespace TheYard.Domain.Features.Factory;

/// <summary>What a posted lane may hold, and the lane it becomes when it holds it.</summary>
public static partial class FactoryRules
{
    /// <summary>The most lanes one reading may carry; the rest are dropped.</summary>
    public const int MostLanes = 50;

    /// <summary>The longest title, note and model, in characters.</summary>
    public const int TitleLength = 60, NoteLength = 200, ModelLength = 40;

    /// <summary>The most gate runs a lane may name.</summary>
    public const int MostGateRuns = 20;

    /// <summary>The most versions a lane keeps; the oldest go first.</summary>
    public const int MostVersions = 20;

    /// <summary>The states a lane may be in.</summary>
    public const string Queued = "queued", Building = "building", Gate = "gate", Stopped = "stopped", Live = "live", Ended = "ended";

    /// <summary>Every state, in the order a lane moves through them.</summary>
    public static readonly IReadOnlyList<string> States = [Queued, Building, Gate, Stopped, Live, Ended];

    /// <summary>The areas a lane's drawing is picked from; anything else is Other.</summary>
    public static readonly IReadOnlyList<string> Areas = ["Search", "Blog", "Speed", "Design", "Docs", "Tests", "Admin", "Other"];

    /// <summary>How far ahead of this process's clock a time may be: the box's clock may be a little ahead.</summary>
    public static readonly TimeSpan Skew = TimeSpan.FromMinutes(5);

    /// <summary>How long a lane is kept: a year.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromDays(366);

    /// <summary>An area as the page draws it: one of <see cref="Areas"/>, matched without case, else Other.</summary>
    /// <param name="area">The area posted.</param>
    public static string AreaOf(string? area) =>
        Areas.FirstOrDefault(known => string.Equals(known, area?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Other";

    /// <summary>The words of a title or note with its spaces folded, or null when it is empty, too long or carries a character the rule refuses.</summary>
    /// <param name="words">The words posted.</param>
    /// <param name="longest">The most characters allowed.</param>
    public static string? Words(string? words, int longest)
    {
        string folded = Spaces().Replace(words ?? "", " ").Trim();
        return folded.Length is 0 || folded.Length > longest || !Plain().IsMatch(folded) ? null : folded;
    }

    /// <summary>A time the rule admits: not ahead of the clock past the skew and not older than a year; null otherwise.</summary>
    /// <param name="at">The time posted.</param>
    /// <param name="now">This process's clock.</param>
    public static DateTimeOffset? Time(DateTimeOffset? at, DateTimeOffset now) =>
        at is { } t && t <= now + Skew && t >= now - Kept ? t.ToUniversalTime() : null;

    /// <summary>
    /// The lane a post becomes, or the one sentence that drops it: a key of 6 to 40 lower-case hex digits and a title
    /// of 1 to 60 plain characters are required; every other field that breaks its rule is left out and the lane kept.
    /// </summary>
    /// <param name="post">The lane as posted.</param>
    /// <param name="now">This process's clock, which is also the lane's seen time.</param>
    public static (FactoryLane? Lane, string? Wrong) Admit(FactoryLanePost post, DateTimeOffset now)
    {
        if (post.Key is not { } key || !Key().IsMatch(key))
        {
            return (null, "key is 6 to 40 lower-case hex digits.");
        }
        if (Words(post.Title, TitleLength) is not { } title)
        {
            return (null, $"title is 1 to {TitleLength} letters, digits, spaces and plain punctuation.");
        }
        string state = States.Contains(post.State ?? "") ? post.State! : Building;
        int? steps = post.Steps is >= 1 and <= 999 ? post.Steps : null;
        int? step = post.Step is { } s && s >= 0 && s <= (steps ?? 999) ? s : null;
        string? model = post.Model is { } m && m.Length <= ModelLength && ModelWords().IsMatch(m) ? m : null;
        string? version = IsVersion(post.Version) ? post.Version : null;
        string? commit = CommitOf(post.Commit);
        IReadOnlyList<long> runs = [.. (post.GateRuns ?? []).Where(run => run > 0).Distinct().Take(MostGateRuns)];
        var shipped = (post.Versions ?? []).Where(posted => posted is not null && IsVersion(posted.Version)).Select(posted => new FactoryShipped(posted.Version!, CommitOf(posted.Commit))).ToList();
        if (version is not null && shipped.All(known => known.Version != version))
        {
            shipped.Add(new FactoryShipped(version, commit));
        }
        IReadOnlyList<FactoryShipped> versions = Newest(shipped);
        if (version is null && versions.Count > 0)
        {
            (version, commit) = (versions[^1].Version, versions[^1].Commit);
        }
        return (new FactoryLane(key, title, AreaOf(post.Area), Words(post.Note, NoteLength), model, state,
            Time(post.QueuedAt, now), Time(post.StartedAt, now), Time(post.FinishedAt, now), step, steps,
            post.Attempt is >= 1 and <= 99 ? post.Attempt.Value : 1, version, commit, runs, now, versions), null);
    }

    /// <summary>
    /// A lane posted again over the copy kept: the new copy's fields, but a version or list of versions already kept is
    /// never replaced by null (an agent that has not asked the cop yet does not know it), and a finished lane that shipped
    /// a version reads live, never ended.
    /// </summary>
    /// <param name="kept">The copy kept.</param>
    /// <param name="posted">The copy just admitted.</param>
    public static FactoryLane Merge(FactoryLane kept, FactoryLane posted)
    {
        var versions = Newest(kept.ShippedVersions().Concat(posted.ShippedVersions())
            .GroupBy(shipped => shipped.Version, StringComparer.Ordinal)
            .Select(group => group.Last() with { Commit = group.Select(shipped => shipped.Commit).LastOrDefault(found => found is not null) }));
        var (version, commit) = posted.Version is not null ? (posted.Version, posted.Commit ?? versions.FirstOrDefault(v => v.Version == posted.Version)?.Commit) : (kept.Version, kept.Commit);
        string state = posted.FinishedAt is not null && posted.State == Ended && versions.Count > 0 ? Live : posted.State;
        return posted with { Version = version, Commit = commit, Versions = versions, State = state };
    }

    /// <summary>The newest <see cref="MostVersions"/> of a list kept oldest first.</summary>
    private static List<FactoryShipped> Newest(IEnumerable<FactoryShipped> versions)
    {
        var all = versions.ToList();
        return all.Skip(Math.Max(0, all.Count - MostVersions)).ToList();
    }

    /// <summary>A commit as the rule admits it, or null.</summary>
    private static string? CommitOf(string? commit) => commit is { } c && Commit().IsMatch(c) ? c : null;

    /// <summary>A version number as the changelog writes it.</summary>
    /// <param name="version">The text to test.</param>
    public static bool IsVersion(string? version) => version is not null && Version().IsMatch(version);

    [GeneratedRegex(@"^[0-9a-f]{6,40}$")]
    private static partial Regex Key();

    [GeneratedRegex(@"^[\p{L}\p{N} .,:;'’""()&/?!+#%\-]+$")]
    private static partial Regex Plain();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[A-Za-z0-9 .\-]+$")]
    private static partial Regex ModelWords();

    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,4}$")]
    private static partial Regex Version();

    [GeneratedRegex(@"^[0-9a-f]{7,40}$")]
    private static partial Regex Commit();
}
