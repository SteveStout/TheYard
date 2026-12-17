using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The read that tells a checkpoint from a model that exited. A live invites run that was cut short or gave no result
/// closes LinkedIn for the day, because it may have ended on a checkpoint, and that held the messages lane on 11/11, 11/28
/// and 11/29 with a drafted follow-up waiting. So after such a run, one short model run opens linkedin.com/feed in the
/// box's Chrome and reads its text once: reading tools only, nothing clicked, typed or sent. The feed read clean when
/// the model answers stop "none", the page it read is the feed, and its words hold no checkpoint, CAPTCHA, sign-in,
/// restriction or limit; then the day stays open and the messages lane runs. Anything else, or no read, closes the day
/// as before. The stream sits in the invites run folder beside the run it judges, and the answer is a line in that
/// run's DONE note. A read that never reached LinkedIn (<see cref="Unread"/>) answered nothing, so the next live run that
/// day reads again before its first lane (<see cref="ClosedDay"/>).
/// </summary>
/// <param name="share">The share.</param>
/// <param name="claude">The CLI.</param>
/// <param name="config">The settings; the invites lane's model reads the feed.</param>
public sealed class FeedCheck(IShare share, IClaudeCli claude, ServerConfig config)
{
    /// <summary>The read's wall-clock limit, in minutes.</summary>
    public const int Minutes = 5;

    /// <summary>The card's note when the feed read clean.</summary>
    public const string Clean = "invites ended without a result; the feed read clean, so messages runs";

    private const string NoResult = "the feed read gave no result";

    private const string Met = "the feed read met ";

    private const string Chrome = "mcp__claude-in-chrome__";

    /// <summary>The answers of a read that never reached LinkedIn: the browser was down, or the read gave no result.</summary>
    public static IReadOnlyList<string> Unread { get; } = [BrowserStop.FeedDown, NoResult];

    private static readonly string[] StopWords =
    [
        "checkpoint", "captcha", "security check", "security verification", "verify you", "sign in", "sign-in", "join now",
        "restrict", "unusual activity", "weekly limit", "temporarily",
    ];

    /// <summary>The read's arguments: the feed opened and its text read, with no tool that clicks, types or sends.</summary>
    /// <param name="lane">The invites lane's settings.</param>
    /// <param name="root">The share's real path.</param>
    public static IReadOnlyList<string> Arguments(LaneConfig lane, string root) =>
    [
        "-p",
        $"Read {root}/systemRules.md, then in the local Linux Chrome (select the one connected browser whose platform is Linux) open https://www.linkedin.com/feed/ in a tab of your own and call get_page_text once, then close that tab. Click nothing, scroll nothing, type nothing and send nothing. Return rows empty and live_invite_count null. stop_condition: a sign-in page is sign_in, a checkpoint or security check is checkpoint, a CAPTCHA is captcha, a restriction is restriction, the weekly limit is weekly_limit, a page that stops answering is browser_down, and none only when the page is the LinkedIn feed. stop_detail: the page's title, then the first 300 characters get_page_text gave, as given. stop_screenshot null.",
        "--model", lane.Model,
        "--effort", lane.Effort,
        "--max-turns", "12",
        "--output-format", "stream-json",
        "--verbose",
        "--json-schema", LaneResultSchema.Json,
        "--chrome",
        "--strict-mcp-config",
        "--add-dir", root,
        "--allowedTools",
        $"Read(//{root.TrimStart('/')}/systemRules.md)",
        Chrome + "list_connected_browsers", Chrome + "select_browser", Chrome + "tabs_context_mcp", Chrome + "tabs_create_mcp", Chrome + "navigate", Chrome + "get_page_text", Chrome + "tabs_close_mcp",
        "--disallowedTools", Chrome + "computer", Chrome + "form_input", Chrome + "javascript_tool", Chrome + "browser_batch", Chrome + "switch_browser", "Bash", "Write", "Edit",
    ];

    /// <summary>Null when the feed read clean; otherwise what the read met. The line goes into the run's DONE note.</summary>
    /// <param name="start">The invites lane's start.</param>
    /// <param name="named">True when the run holds a blocked row or a send off its list, which a down browser does not explain.</param>
    /// <param name="ct">Stops the read.</param>
    public async Task<string?> ProblemAsync(LaneStart start, bool named, CancellationToken ct)
    {
        (string folder, string? problem) = await ReadAsync(start, "feedread.jsonl", ct);
        string said = problem is null ? "clean, so LinkedIn stays open and the messages lane runs"
            : problem == BrowserStop.FeedDown && !named ? $"{problem}; the rest of this run is held, and LinkedIn is not closed for the day: a down browser is not LinkedIn's stop"
            : $"{problem}; LinkedIn is closed for the day as before";
        await share.AppendAsync($"{folder}/DONE.md", string.Create(CultureInfo.InvariantCulture, $"\nFeed read after the run (feedread.jsonl): {said}.\n"), ct);
        return problem;
    }

    /// <summary>
    /// The same read at the start of a later run, for a day closed on a read that never reached LinkedIn. It writes no DONE
    /// note: a note with no HELD line in a slot's folder would read as an invites lane that already ran.
    /// </summary>
    /// <param name="run">The run, before its first lane.</param>
    /// <param name="ct">Stops the read.</param>
    public async Task<string?> AgainAsync(LaneStart run, CancellationToken ct) => (await ReadAsync(run, "feedagain.jsonl", ct)).Problem;

    private async Task<(string Folder, string? Problem)> ReadAsync(LaneStart start, string stream, CancellationToken ct)
    {
        LaneConfig lane = config.For(Lane.Invites);
        string folder = RunSlot.RunFolder(start.Day, Lane.Invites, lane.Model, start.Dry, start.Slot);
        string runFolder = share.Full(folder);
        ClaudeRun run = await claude.RunAsync(new ClaudeRequest(Arguments(lane, share.Root), runFolder, $"{runFolder}/{stream}", TimeSpan.FromMinutes(Minutes)), ct);
        return (folder, Problem(LaneResult.FromLine(run.ResultLine)));
    }

    /// <summary>Null when the answer is a clean read of the feed; otherwise what it met.</summary>
    /// <param name="answer">The read's structured answer, or null when it gave none.</param>
    public static string? Problem(LaneResult? answer)
    {
        if (answer is null)
        {
            return NoResult;
        }
        if (answer.StopCondition != "none")
        {
            return Met + answer.StopCondition;
        }
        string page = answer.StopDetail ?? string.Empty;
        if (!page.Contains("feed", StringComparison.OrdinalIgnoreCase))
        {
            return "the feed read did not answer the feed";
        }
        return StopWords.FirstOrDefault(word => page.Contains(word, StringComparison.OrdinalIgnoreCase)) is { } met ? $"the feed read carried \"{met}\"" : null;
    }
}
