using System.Globalization;

namespace JobHunt.Domain.Features.Watch;

/// <summary>What the W19 heal does on a tick, from the deploy log and the clock.</summary>
public enum FunctionCodeStep
{
    /// <summary>Nothing: the rung passes, or a start for this commit is under an hour old, or the line is already told.</summary>
    None,

    /// <summary>Start deploy-function.yml for main's functions commit, once.</summary>
    Start,

    /// <summary>The start is an hour old and the rung still fails: the NOT WORKING line.</summary>
    Tell,
}

/// <summary>
/// W19, the Function's code: the commit the running Function was published from (the one its health route answers)
/// against main's newest commit that touched functions/. Behind is a failure only when that commit is over 45 minutes
/// old (deploy-function.yml's own timeout) and no deploy-function.yml run is queued or running; the heal starts that
/// workflow for the commit once, and a failure an hour after the start is a NOT WORKING line. A deploy never turns a
/// send on: the workflow changes no app setting and deploys only a commit on main.
/// </summary>
public static class FunctionCode
{
    /// <summary>The rung's number.</summary>
    public const string Test = "W19";

    /// <summary>The rung's name.</summary>
    public const string Name = "the Function's code";

    /// <summary>Where it reads.</summary>
    public const string Source = "the Function's own commit (/api/merger/health), main's newest functions/ commit and deploy-function.yml's runs from the GitHub API";

    /// <summary>The share file the health route answers the newest reading from: word, running, main, read time.</summary>
    public const string File = "dispatch/watch/function-code.tsv";

    /// <summary>One line a deploy the heal started: main's functions commit, the start's instant, GitHub's answer.</summary>
    public const string Log = "dispatch/watch/function-deploys.tsv";

    /// <summary>The start of this rung's NOT WORKING line, which names no W number.</summary>
    public const string NotWorkingStart = "NOT WORKING: the job-hunt Function is on ";

    /// <summary>How long a new functions commit may take to deploy, deploy-function.yml's own timeout.</summary>
    public static readonly TimeSpan Deploying = TimeSpan.FromMinutes(45);

    /// <summary>How long after the heal's start a failure is a NOT WORKING line.</summary>
    public static readonly TimeSpan Retry = TimeSpan.FromMinutes(60);

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>W19 from what was read.</summary>
    /// <param name="running">The commit this Function was published from; null for an unstamped build.</param>
    /// <param name="main">Main's newest commit under functions/; null when GitHub did not answer.</param>
    /// <param name="mainAt">When that commit was made.</param>
    /// <param name="holds">Whether the running commit already holds it (GitHub's compare said identical or ahead); null when not read.</param>
    /// <param name="deploying">Whether a deploy-function.yml run is queued or in progress; null when not read.</param>
    /// <param name="now">The tick's instant.</param>
    public static WatchResult Judge(string? running, string? main, DateTimeOffset? mainAt, bool? holds, bool? deploying, DateTimeOffset now)
    {
        if (main is null)
        {
            return new WatchResult(Test, Name, null, "GitHub did not answer", Source);
        }
        if (running is null)
        {
            return new WatchResult(Test, Name, null, $"this build names no commit, main's functions code {Short(main)}", Source);
        }
        string pair = $"on {Short(running)}, main's functions code {Short(main)}";
        if (Same(running, main))
        {
            return new WatchResult(Test, Name, true, $"{pair}: equal", Source);
        }
        if (holds == true)
        {
            return new WatchResult(Test, Name, true, $"{pair}: held by the running build", Source);
        }
        if (mainAt is { } at && now - at < Deploying)
        {
            return new WatchResult(Test, Name, true, $"{pair}: behind under 45 minutes (rolling)", Source);
        }
        return deploying switch
        {
            true => new WatchResult(Test, Name, true, $"{pair}: behind, a deploy is running", Source),
            null => new WatchResult(Test, Name, null, $"{pair}: behind, the deploy runs not read", Source),
            false => new WatchResult(Test, Name, false, $"{pair}: behind since {Clock(mainAt)}", Source),
        };
    }

    /// <summary>The heal's step: a start once a commit, the NOT WORKING line an hour after it.</summary>
    /// <param name="result">The tick's W19.</param>
    /// <param name="main">Main's functions commit the rung read.</param>
    /// <param name="log">The deploy log's text.</param>
    /// <param name="now">The tick's instant.</param>
    public static FunctionCodeStep Step(WatchResult result, string? main, string log, DateTimeOffset now)
    {
        if (result.Pass != false || main is null)
        {
            return FunctionCodeStep.None;
        }
        return Started(log, main) is not { } at ? FunctionCodeStep.Start : now - at >= Retry ? FunctionCodeStep.Tell : FunctionCodeStep.None;
    }

    /// <summary>When the heal started a deploy of a commit, from the log; null when it never did.</summary>
    /// <param name="log">The deploy log's text.</param>
    /// <param name="main">The commit.</param>
    public static DateTimeOffset? Started(string log, string main) =>
        (log ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r').Split('\t'))
            .Where(c => c.Length >= 2 && c[0] == main && DateTimeOffset.TryParse(c[1], Inv, DateTimeStyles.None, out _))
            .Select(c => (DateTimeOffset?)DateTimeOffset.Parse(c[1], Inv, DateTimeStyles.None)).FirstOrDefault();

    /// <summary>The deploy log's line for a start.</summary>
    /// <param name="main">The commit started.</param>
    /// <param name="now">The instant.</param>
    /// <param name="answer">What GitHub answered, "dispatch deploy-function 204".</param>
    public static string LogLine(string main, DateTimeOffset now, string answer) =>
        $"{main}\t{now.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", Inv)}\t{answer.Replace('\t', ' ').Replace('\n', ' ')}\n";

    /// <summary>The NOT WORKING line (RULE 77 check 4) for a commit the heal could not bring live in an hour.</summary>
    /// <param name="running">The running commit.</param>
    /// <param name="main">Main's functions commit.</param>
    /// <param name="mainAt">When it was made.</param>
    /// <param name="link">The newest deploy run's page.</param>
    public static string NotWorking(string running, string main, DateTimeOffset? mainAt, string link) =>
        $"{NotWorkingStart}{Short(running)} and main's functions code is {Short(main)} since {Clock(mainAt)}. Tried: two deploys. Needs you: nothing yet, the run's link is {link}.";

    /// <summary>The reading the health route answers: word, running commit, main's functions commit, read time (Central HH:mm).</summary>
    /// <param name="result">The tick's W19.</param>
    /// <param name="running">The running commit.</param>
    /// <param name="main">Main's functions commit.</param>
    /// <param name="local">The tick's Central time.</param>
    public static string Row(WatchResult result, string? running, string? main, DateTime local) =>
        $"{result.Word}\t{running ?? string.Empty}\t{main ?? string.Empty}\t{local.ToString("yyyy-MM-dd HH:mm", Inv)}\n";

    /// <summary>The first seven characters of a commit.</summary>
    /// <param name="sha">The commit.</param>
    public static string Short(string sha) => sha.Length > 7 ? sha[..7] : sha;

    /// <summary>Whether two commits are one: either is the other's prefix, seven characters at least.</summary>
    /// <param name="a">One commit.</param>
    /// <param name="b">The other.</param>
    public static bool Same(string? a, string? b) => a is { Length: >= 7 } x && b is { Length: >= 7 } y && (x.StartsWith(y, StringComparison.OrdinalIgnoreCase) || y.StartsWith(x, StringComparison.OrdinalIgnoreCase));

    private static string Clock(DateTimeOffset? at) => at is { } t ? Shared.Clock.CentralClock.Local(t).ToString("M/d HH:mm", Inv) : "an unknown time";
}
