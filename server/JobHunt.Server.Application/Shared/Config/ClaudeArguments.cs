namespace JobHunt.Server.Application.Shared.Config;

/// <summary>
/// The CLI's arguments for a lane. The allowed list is the safety: in print mode a tool not on it is refused, and that is
/// the safe failure, so nothing here ever skips the permission check. Write is scoped to the run folder and Bash is not
/// listed at all. A dry run's list holds only reading tools: without `computer` or `form_input` the model has no way to
/// click, so a dry run cannot send whatever its prompt says. The live list leaves out `browser_batch` and
/// `javascript_tool`, because a batch or a script against linkedin.com is the loop the human pace rule forbids.
/// --strict-mcp-config leaves the extension as the only server, so no mail or calendar connector is even loaded, and the
/// refused list names what the allowed list already leaves out, so nothing rests on one list alone. With a second
/// computer's Chrome connected the extension answers nothing until a browser is selected, so every run may select one;
/// the lane doc says it is this box's and no other. switch_browser stays refused: it pages every Chrome for a click. The
/// apply lane may write anywhere in its run folder but the essay desk's verdicts, which only the program writes. The feed
/// reads the share's inputs it ranks from and LinkedIn, and live it gets `computer` for scrolling and screenshots only;
/// no form tool, so it can fill nothing and send nothing. The network lane reads LinkedIn Messaging the same way, with
/// nothing of the share's but its run folder and its lane doc, clicking only to open a read thread or load more. A slot
/// run for one caught role tells the feed so in the prompt and lets it read that role's hand-off and nothing more; the
/// lane doc is unchanged. The comment line runs twice: a read run with the feed's reading tools, and, live and only when
/// the roll picked any, an edit run whose one acting tool is `computer`, for the real clicks and keys of LinkedIn's own
/// Edit; no form tool, so nothing can replace a comment's text wholesale. Its scope, Steve's own comments and one line
/// under each, is the lane doc's. The invites canary is the one dry run that may click: it gets `computer` and no form
/// tool, and its prompt opens LinkedIn's "Add a note" dialog on its one row by reference (`find`, then a click on the
/// reference it returned), records which of the dialog's controls `find` or `read_page` saw, closes it, and only then
/// takes its one screenshot, typing nothing and sending nothing. Why: the canary has to reach the step the morning's send
/// goes through, and the captures that froze the morning's sends were each taken while one of LinkedIn's menus or dialogs
/// was open, so the canary proves the dialog can be read with no capture at all and takes its screenshot only once every
/// overlay is closed. Every other dry run, the morning's own dry run of invites among them, keeps its reading list.
/// </summary>
public static class ClaudeArguments
{
    private const string Chrome = "mcp__claude-in-chrome__";

    private const string RecountTurns = "80";

    private static readonly string[] Reading = ["list_connected_browsers", "select_browser", "tabs_context_mcp", "tabs_create_mcp", "tabs_close_mcp", "navigate", "read_page", "get_page_text", "find"];

    private static readonly string[] Acting = ["computer", "form_input"];

    private static readonly string[] Scrolling = [.. Reading, "computer"];

    private static readonly string[] FeedReads =
    [
        "PRIORITY-BOARD.md", "Job_Hunt_Tracker.csv", "inbox/tracker-inbox/**", "staging/apply-*/OUTREACH-DRAFTS.md", "MANAGER-DIRECT-LANE.md",
        "INBOUND-HIDDEN-2026-10-08.md", "linkedin-proof/QUEUE-*.md", "linkedin-proof/FEED-HOLD.md", "CONVENTIONS.md", "targeting-criteria.md",
    ];

    private static readonly string[] Refused =
    [
        "Bash", "Task", "Agent", "WebFetch", "WebSearch", "CronCreate", "CronDelete", "CronList", "RemoteTrigger", "Workflow", "Skill", "SendMessage", "PushNotification", "ScheduleWakeup",
        "NotebookEdit", "EnterWorktree", "ExitWorktree", "DesignSync", Chrome + "browser_batch", Chrome + "javascript_tool", Chrome + "shortcuts_execute", Chrome + "shortcuts_list", Chrome + "gif_creator",
        Chrome + "upload_image", Chrome + "read_network_requests", Chrome + "read_console_messages", Chrome + "switch_browser",
    ];

    /// <summary>The argument list.</summary>
    /// <param name="config">The lane's settings.</param>
    /// <param name="lane">The lane.</param>
    /// <param name="share">The share's real path.</param>
    /// <param name="runFolder">The run folder's real path.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="role">The caught role a slot run's feed works, or null.</param>
    /// <param name="canary">True for the canary's run (its own slot); it changes only the invites canary, see <see cref="DialogCanary"/>.</param>
    public static IReadOnlyList<string> For(LaneConfig config, Lane lane, string share, string runFolder, bool dry, RoleHandoff? role = null, bool canary = false)
    {
        var arguments = new List<string>
        {
            "-p", Prompt(lane, share, runFolder, dry, role, canary),
            "--model", config.Model,
            "--effort", config.Effort,
            "--max-turns", config.MaxTurns.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--output-format", "stream-json",
            "--verbose",
            "--json-schema", LaneResultSchema.Json,
            "--chrome",
            "--strict-mcp-config",
            "--add-dir", share,
            "--allowedTools",
        };
        arguments.AddRange(Allowed(lane, share, runFolder, dry, role, canary));
        arguments.Add("--disallowedTools");
        arguments.AddRange(Refused);
        if (lane == Lane.Apply)
        {
            arguments.AddRange(new[] { "Write", "Edit" }.Select(tool => $"{tool}({Rooted(runFolder)}/essays/*.verdict)"));
        }
        return arguments;
    }

    /// <summary>
    /// The argument list for the recount, the short run before the invite lane that gives the program the count from the
    /// sent page. It holds no form tool, and it scrolls with `computer`, which a dry run does not get.
    /// </summary>
    /// <param name="config">The lane's settings.</param>
    /// <param name="share">The share's real path.</param>
    /// <param name="runFolder">The run folder's real path.</param>
    /// <param name="dry">True for a dry run.</param>
    public static IReadOnlyList<string> Recount(LaneConfig config, string share, string runFolder, bool dry)
    {
        var arguments = new List<string>
        {
            "-p", $"Read {share}/nightly/{RunSlot.Doc(Lane.Invites)} and do its section Recount and nothing else. JOBHUNT={share}. DRY_RUN={dry.ToString().ToLowerInvariant()}. Send nothing, click no button but the sent page's Load more (at most 10 times), return rows empty.",
            "--model", config.Model,
            "--effort", config.Effort,
            "--max-turns", RecountTurns,
            "--output-format", "stream-json",
            "--verbose",
            "--json-schema", LaneResultSchema.Json,
            "--chrome",
            "--strict-mcp-config",
            "--add-dir", share,
            "--allowedTools",
            $"Read({Rooted(share)}/nightly/{RunSlot.Doc(Lane.Invites)})",
            $"Read({Rooted(share)}/systemRules.md)",
        };
        arguments.AddRange((dry ? Reading : Scrolling).Select(tool => Chrome + tool));
        arguments.Add("--disallowedTools");
        arguments.AddRange(Refused);
        return arguments;
    }

    /// <summary>
    /// The argument list for the sent-page read after a live invites run (SentPageCheck): the cards on LinkedIn's sent-invitations
    /// page, one row each, read only, so a claimed invite is proven by its person's name on a Pending card. The page loads past
    /// its newest 10 cards only as it scrolls, so the read gets `computer`, as the recount does, and no form tool.
    /// </summary>
    /// <param name="config">The invites lane's settings.</param>
    /// <param name="share">The share's real path.</param>
    public static IReadOnlyList<string> SentPage(LaneConfig config, string share)
    {
        var arguments = new List<string>
        {
            "-p", $"Read {share}/systemRules.md, then open https://www.linkedin.com/mynetwork/invitation-manager/sent/ in the local Linux Chrome and read its cards top to bottom, stopping at the first card older than 1 week. The page shows 10 cards at first: scroll down to load more cards until one older than 1 week shows or no more load. Click nothing but the page's Load more, at most 3 times; type nothing and send nothing. Return one row per card: row numbered from 1, outcome \"skipped\", reason the card's age as shown, person the card's name exactly as shown, title its headline, profile_url its profile link, and evidence with pending true when the card shows Withdraw and every other evidence field null. live_invite_count is the number of cards. A sign-in page, a checkpoint, a CAPTCHA or a restriction is that stop_condition with nothing clicked; a page that stops answering is browser_down. JOBHUNT={share}.",
            "--model", config.Model,
            "--effort", config.Effort,
            "--max-turns", RecountTurns,
            "--output-format", "stream-json",
            "--verbose",
            "--json-schema", LaneResultSchema.Json,
            "--chrome",
            "--strict-mcp-config",
            "--add-dir", share,
            "--allowedTools",
            $"Read({Rooted(share)}/systemRules.md)",
        };
        arguments.AddRange(Scrolling.Select(tool => Chrome + tool));
        arguments.Add("--disallowedTools");
        arguments.AddRange(Refused);
        return arguments;
    }

    /// <summary>The argument list for the comment line's edit run, live only: the read run's list and prompt, the edit phase named.</summary>
    /// <param name="config">The lane's settings.</param>
    /// <param name="share">The share's real path.</param>
    /// <param name="runFolder">The run folder's real path.</param>
    public static IReadOnlyList<string> CommentEdit(LaneConfig config, string share, string runFolder)
    {
        var arguments = For(config, Lane.Commentline, share, runFolder, dry: false).ToList();
        arguments[1] = $"Read {share}/nightly/{RunSlot.Doc(Lane.Commentline)} and do its section Edit and nothing else. JOBHUNT={share}. RUN_DIR={runFolder}. PHASE=edit. Worklist at {runFolder}/{CommentPicks.EditFile}. DRY_RUN=false.";
        return arguments;
    }

    /// <summary>The allowed tools: exactly the browser tools the lane needs, plus Read and Write under the run folder.</summary>
    /// <param name="lane">The lane.</param>
    /// <param name="share">The share's real path.</param>
    /// <param name="runFolder">The run folder's real path.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="role">The caught role a slot run's feed works, whose hand-off it may read, or null.</param>
    /// <param name="canary">True for the canary's run; the invites canary alone gains `computer`, never a form tool.</param>
    public static IReadOnlyList<string> Allowed(Lane lane, string share, string runFolder, bool dry, RoleHandoff? role = null, bool canary = false)
    {
        var tools = new List<string>
        {
            $"Read({Rooted(runFolder)}/**)",
            $"Read({Rooted(share)}/nightly/{RunSlot.Doc(lane)})",
            $"Read({Rooted(share)}/systemRules.md)",
            $"Edit({Rooted(runFolder)}/**)",
            $"Write({Rooted(runFolder)}/**)",
        };
        if (lane == Lane.Apply)
        {
            tools.Add($"Read({Rooted(share)}/standard-answers.md)");
            tools.Add($"Read({Rooted(share)}/targeting-criteria.md)");
            tools.Add($"Read({Rooted(share)}/EVIDENCE-BANK.md)");
            tools.Add($"Read({Rooted(share)}/writing-samples.md)");
        }
        if (lane == Lane.Feed)
        {
            tools.AddRange(FeedReads.Select(path => $"Read({Rooted(share)}/{path})"));
            tools.Add("Glob");
            tools.Add("Grep");
            if (role is not null)
            {
                tools.Add($"Read({Rooted(share)}/{role.Path})");
            }
        }
        tools.AddRange(Reading.Select(tool => Chrome + tool));
        if (DialogCanary(lane, dry, canary))
        {
            tools.Add(Chrome + "computer");
        }
        else if (!dry && lane is Lane.Feed or Lane.Network or Lane.Commentline)
        {
            tools.Add(Chrome + "computer");
        }
        else if (!dry)
        {
            tools.AddRange(Acting.Select(tool => Chrome + tool));
            if (lane == Lane.Apply)
            {
                tools.Add(Chrome + "file_upload");
            }
        }
        return tools;
    }

    /// <summary>The prompt: the lane's doc on the share does the talking.</summary>
    /// <param name="lane">The lane.</param>
    /// <param name="share">The share's real path.</param>
    /// <param name="runFolder">The run folder's real path.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="role">The caught role a slot run's feed works, or null.</param>
    /// <param name="canary">True for the canary's run; the invites canary's dry line is <see cref="DialogCheck"/>.</param>
    public static string Prompt(Lane lane, string share, string runFolder, bool dry, RoleHandoff? role = null, bool canary = false) =>
        $"Read {share}/nightly/{RunSlot.Doc(lane)} and follow it. JOBHUNT={share}. RUN_DIR={runFolder}. "
        + (lane switch
        {
            Lane.Feed when role is not null => $"Candidates go to {runFolder}/candidates.json. {RolePrompt(share, role)}",
            Lane.Feed => $"Candidates go to {runFolder}/candidates.json.",
            Lane.Network => $"High-water mark in {runFolder}/high-water.txt. Threads go to {runFolder}/network-threads.tsv and {runFolder}/threads/.",
            Lane.Commentline => $"PHASE=read. WINDOW_HOURS={CommentPicks.Window(dry)}. Comments go to {runFolder}/comments.json.",
            Lane.Apply when role is not null => $"Worklist at {runFolder}/worklist.tsv. {ApplyRolePrompt(role)}",
            _ => $"Worklist at {runFolder}/worklist.tsv.",
        })
        + $" DRY_RUN={dry.ToString().ToLowerInvariant()}."
        + (DialogCanary(lane, dry, canary) ? DialogCheck
            : dry ? " Dry run: read pages only, no click, no fill, no send; your tool list holds no click." : lane == Lane.Invites ? InviteCounter.Line : string.Empty);

    /// <summary>True for the one run that opens the note dialog: the invites lane's canary, which is always dry.</summary>
    /// <param name="lane">The lane.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="canary">True for the canary's run.</param>
    public static bool DialogCanary(Lane lane, bool dry, bool canary) => canary && dry && lane == Lane.Invites;

    /// <summary>
    /// What the invites canary is told in place of the dry run's read-only line: the steps of the lane doc's send up to the
    /// open note box and no further, every click on a reference `find` returned and no screenshot while a menu or a dialog
    /// is open, a report of which controls `find` and `read_page` saw, the dialog closed, one screenshot after that, and how
    /// each outcome is reported. A freeze, a click that opened nothing, or a note box or Send neither reader can see fails
    /// the canary, because the morning's send would then fall back to the capture that freezes. A Connect click that sent
    /// an invitation with no note is reported by fixed words, so the program can say it to a person. It overrides the lane
    /// doc's Dry run section, which says the tool list holds no click. Of the two Connects `find` lists it clicks the
    /// profile card's, and a click on the scroll bar's copy, which opens a new tab, is closed and taken once on the card's.
    /// </summary>
    public const string DialogCheck =
        " Canary: this one row is the note dialog check, and it overrides the lane doc's Dry run section. Your tool list holds `computer` for this alone."
        + " Open the row's profile. Find Connect with `find`; when it is not on the page, find the profile's More button, click it by its reference, then find Connect in the open menu and click it by its reference. `find` lists the profile's Connect and More twice: the profile card's, named in \"Message More\", and a copy in the bar that shows only once the page scrolls, named in \"<the person's name> More Message ...\", whose click lands on the page's top navigation and opens a new tab; click the one `find` names in \"Message More\" and not hidden, never the bar's copy."
        + " In the dialog that opens, find Add a note with `find`, then click Add a note by its reference."
        + " Take no screenshot while a menu or a dialog is open."
        + " With `find`, look for four things in the open dialog: the note box, LinkedIn's character counter, Send, and the dialog's Dismiss (X). For any of the four `find` does not return, call `read_page` once and look there; say for each control which of the two saw it."
        + " Then press Escape, or click Dismiss by its reference, until `find` sees no dialog; then take one `computer` screenshot at scale 0.5 and read the profile once more."
        + " That screenshot is best effort: when it times out, say so in the reason and report the row as below all the same."
        + " Never type a character, never click Send or Send without a note, and click nothing else on the page."
        + " If the Connect click opened no dialog, read the profile once with `get_page_text`: when it now reads Pending, the click sent an invitation with no note, so report the row `failed` with a reason that starts exactly \"canary: SENT WITHOUT A NOTE to <the person's name>\", click nothing else, and close the tab. When it still reads Connect and the click opened a new tab and no dialog, close that new tab with `tabs_close_mcp`, click the card's copy by its reference once, go on as above, and say in the reason that the first click opened a new tab; only a second click that opens no dialog fails the row as below."
        + " Report the row `skipped`, reason \"canary: Add a note opened and closed, nothing typed; find saw <the four, or the ones it missed, and what read_page saw of those>\", when the dialog closed;"
        + " `skipped`, reason \"canary: no Connect on the profile\", when the profile shows no Connect anywhere (Pending or Message), opening nothing;"
        + " `failed`, reason \"canary: find and read_page both missed <the note box | Send>\", when neither tool can see the note box or neither can see Send (a counter or a Dismiss neither tool sees is said in the reason and fails nothing);"
        + " and `failed`, with what happened, when a click by reference opened no menu or dialog, Connect or Add a note did not open, a `find` or `read_page` call timed out with the menu or the dialog open, or the dialog would not close."
        + " A page that stops answering is stop_condition browser_down. Nothing is ever `sent` here; evidence stays null.";

    /// <summary>
    /// What a slot run tells the feed: the one role, read from its hand-off, in place of the ranked inputs; one person at
    /// that company, bucket A; and for a budget-flagged role the timeline question in place of the no-oriented one.
    /// </summary>
    private static string RolePrompt(string share, RoleHandoff role) =>
        $"POUNCE_ROLE={share}/{role.Path}. This run is for that one caught role only: {role.Company}, {role.Title}, {role.Url}. "
        + $"The inputs in rank order do not apply: find the one person who owns headcount for that seat at {role.Company}, read the seat live, and write at most one candidate, at {role.Company} and nowhere else, hot A."
        + (role.Budget ? $" The role went live in the last 21 days of the year: its one question is \"{TextCheck.Timeline}\" in place of the no-oriented ask." : string.Empty);

    /// <summary>
    /// What a slot run tells the apply lane: the one role, and that a form needing Steve is a blocked row whose reason
    /// names the control he has to answer, word for word, so the blockers list can say exactly what is waiting on him.
    /// </summary>
    private static string ApplyRolePrompt(RoleHandoff role) =>
        $"This run is for one caught role only: {role.Company}, {role.Title}, {role.Url}. Submit only when nothing on the form needs Steve. "
        + "A sign-in, an account, a signature, a covenant, an arbitration page or a required question no banked answer covers is a blocked row, never a guess: "
        + "its reason begins \"needs Steve:\" and names the exact control as the page labels it, such as the field \"Desired start date\" or the checkbox \"I agree to the arbitration terms\".";

    private static string Rooted(string absolute) => "//" + absolute.TrimStart('/');
}
