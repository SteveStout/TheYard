namespace JobHunt.Server.Application.Shared.Ports;

/// <summary>A file on the share, with when it last changed.</summary>
/// <param name="Path">The path relative to the share's root.</param>
/// <param name="Changed">The last write.</param>
public sealed record ShareFile(string Path, DateTimeOffset Changed);

/// <summary>The job-hunt share. Every write goes through the write policy before it reaches the disk.</summary>
public interface IShare
{
    /// <summary>The share's real path, with any link resolved.</summary>
    string Root { get; }

    /// <summary>The real path of a relative one.</summary>
    /// <param name="relative">The path relative to the root.</param>
    string Full(string relative);

    /// <summary>A file's text, with any byte order mark gone.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="ct">Stops the read.</param>
    Task<string> ReadAsync(string relative, CancellationToken ct);

    /// <summary>The end of a file.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="bytes">How much of the end.</param>
    /// <param name="ct">Stops the read.</param>
    Task<string> TailAsync(string relative, int bytes, CancellationToken ct);

    /// <summary>The files in a folder matching a pattern, not recursive; empty when the folder is missing.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="pattern">The pattern.</param>
    /// <param name="ct">Stops the read.</param>
    Task<IReadOnlyList<ShareFile>> ListAsync(string folder, string pattern, CancellationToken ct);

    /// <summary>The folders in a folder matching a pattern, as relative paths; empty when the folder is missing.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="pattern">The pattern.</param>
    /// <param name="ct">Stops the read.</param>
    Task<IReadOnlyList<string>> FoldersAsync(string folder, string pattern, CancellationToken ct);

    /// <summary>True when the file exists.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="ct">Stops the read.</param>
    Task<bool> ExistsAsync(string relative, CancellationToken ct);

    /// <summary>Writes a file in a run folder, replacing what is there.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="text">The text.</param>
    /// <param name="ct">Stops the write.</param>
    Task WriteAsync(string relative, string text, CancellationToken ct);

    /// <summary>Creates a file that must not exist and reads it back; a spool file is written once.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="text">The text.</param>
    /// <param name="ct">Stops the write.</param>
    Task WriteNewAsync(string relative, string text, CancellationToken ct);

    /// <summary>Adds to the end of a file, making it if it is not there.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="text">The text.</param>
    /// <param name="ct">Stops the write.</param>
    Task AppendAsync(string relative, string text, CancellationToken ct);

    /// <summary>Renames a file inside its own folder, so a second run there starts clean; never over a file that is there.</summary>
    /// <param name="relative">The path.</param>
    /// <param name="name">The new name, with no folder in it.</param>
    /// <param name="ct">Stops the rename.</param>
    Task SetAsideAsync(string relative, string name, CancellationToken ct);

    /// <summary>Copies a local file into a run folder.</summary>
    /// <param name="from">The local path.</param>
    /// <param name="relative">The path on the share.</param>
    /// <param name="ct">Stops the copy.</param>
    Task CopyInAsync(string from, string relative, CancellationToken ct);
}

/// <summary>The mount the share is read through.</summary>
public interface IMount
{
    /// <summary>Null when the share reads fresh, repairing it once if it has to; otherwise the line saying why it does not.</summary>
    /// <param name="ct">Stops the check.</param>
    Task<string?> FreshAsync(CancellationToken ct);
}

/// <summary>The one-run-at-a-time lock.</summary>
public interface IRunLock
{
    /// <summary>The held lock, or null when another run holds it inside the ceiling.</summary>
    /// <param name="dayFolder">The day's folder, the parent of the run folders.</param>
    /// <param name="ct">Stops the attempt.</param>
    Task<IAsyncDisposable?> TakeAsync(string dayFolder, CancellationToken ct);
}

/// <summary>The desktop the browser runs on.</summary>
public interface IDesktop
{
    /// <summary>Null when Chrome is running or was started; otherwise the line saying why it is not.</summary>
    /// <param name="ct">Stops the check.</param>
    Task<string?> EnsureChromeAsync(CancellationToken ct);
}

/// <summary>
/// Asks whether the browser path answers again after a lane reported that the page stopped answering. It goes nowhere
/// near LinkedIn: a pass means Chrome runs and the extension drives a tab of its own, so the next LinkedIn lane may start.
/// </summary>
public interface IBrowserCheck
{
    /// <summary>Ok with the time it passed, or not ok with the probe's own line saying why.</summary>
    /// <param name="ct">Stops the check.</param>
    Task<(bool Ok, string Line)> CheckAsync(CancellationToken ct);
}

/// <summary>One step of the box's browser retry ladder.</summary>
/// <param name="Up">True when the browser answered (the step exited 0).</param>
/// <param name="Line">What the step printed: the check it read, the rung it climbed, or why it waits.</param>
/// <param name="Next">When the ladder's state file says its next check is due, or null when it names none.</param>
public sealed record LadderStep(bool Up, string Line, DateTimeOffset? Next);

/// <summary>
/// The browser retry ladder the dispatcher and the canary already climb (RULE 86 item 4): three retries with backoff, a
/// Chrome restart, one push to Steve's phone, then a check every ten minutes. The ladder is the dispatch folder's own
/// program; the run calls it a step at a time and never carries a copy of its rungs.
/// </summary>
public interface IBrowserLadder
{
    /// <summary>Climbs one rung, or answers from the state file when the next check is not due yet.</summary>
    /// <param name="fresh">True to drop a trusted pass first, for a caller that saw the browser fail or follows a boot.</param>
    /// <param name="ct">Stops the step.</param>
    Task<LadderStep> StepAsync(bool fresh, CancellationToken ct);
}

/// <summary>How long the box has been up since its last boot, so a run the timer caught up after a boot can wait for the browser.</summary>
public interface IUptime
{
    /// <summary>The time since the boot, or null when it could not be read.</summary>
    TimeSpan? Read();
}

/// <summary>One headless model run.</summary>
/// <param name="Arguments">The CLI's arguments.</param>
/// <param name="WorkingFolder">Where it runs.</param>
/// <param name="StreamFile">The real path the stream is kept at.</param>
/// <param name="Timeout">The wall-clock limit.</param>
/// <param name="Essays">A live apply run's folder on the share, whose essays the essay desk answers while the model runs; null for every other run.</param>
public sealed record ClaudeRequest(IReadOnlyList<string> Arguments, string WorkingFolder, string StreamFile, TimeSpan Timeout, string? Essays = null);

/// <summary>How a model run ended.</summary>
/// <param name="ExitCode">The process's exit code.</param>
/// <param name="TimedOut">True when the program killed it at the limit.</param>
/// <param name="ResultLine">The stream's result line, or null.</param>
public sealed record ClaudeRun(int ExitCode, bool TimedOut, string? ResultLine)
{
    /// <summary>True when the CLI's sign-in refused the run, so the model never ran.</summary>
    public bool SignedOut => SignIn.Expired(ResultLine);
}

/// <summary>The Claude CLI.</summary>
public interface IClaudeCli
{
    /// <summary>Runs the CLI to its end or the limit.</summary>
    /// <param name="request">The run.</param>
    /// <param name="ct">Stops the run.</param>
    Task<ClaudeRun> RunAsync(ClaudeRequest request, CancellationToken ct);
}

/// <summary>make_ref.py, the one place a link code is minted.</summary>
public interface ICodeMinter
{
    /// <summary>A new code, or null when the helper failed.</summary>
    /// <param name="person">The person, or the role when no name is known yet.</param>
    /// <param name="company">The company.</param>
    /// <param name="role">The row's role column: a posting's title, or what a public comment was about; empty for a note.</param>
    /// <param name="lane">The lane the code's row names: the morning's own, or the slot a caught role's run works, so a pounce note's code says so.</param>
    /// <param name="ct">Stops the mint.</param>
    Task<string?> MintAsync(string person, string company, string role, string lane, CancellationToken ct);
}

/// <summary>hunter_find.py and leaders.py add --paired, the email leg's two helpers on the share.</summary>
public interface IPairedEmail
{
    /// <summary>
    /// RULE 87's email leg for one poster: hunter_find.py for the address (KEEP only), then leaders.py add --paired for the
    /// Track A row. The answer is the helpers' own line: WRITTEN, REFUSED, DROP or CAP and why.
    /// </summary>
    /// <param name="contact">The poster.</param>
    /// <param name="ct">Stops the helpers.</param>
    Task<string> WriteAsync(PairedContact contact, CancellationToken ct);
}

/// <summary>leaders.py confirm, which writes a sent invite's live profile read back as the seat's proof.</summary>
public interface ISeatProof
{
    /// <summary>
    /// Sets the seat's source and date on the person's contact row and lifts its --unconfirmed hold, or drops the person
    /// as moved. The answer is the helper's own line: CONFIRMED, MOVED or NOTFOUND and who.
    /// </summary>
    /// <param name="read">The seat read.</param>
    /// <param name="ct">Stops the helper.</param>
    Task<string> ConfirmAsync(SeatRead read, CancellationToken ct);
}

/// <summary>build_tailored_resume.py, the one place a resume gets a posting's title as its headline.</summary>
public interface IResumeBuilder
{
    /// <summary>The build for one application; a build that stopped carries its reason in Failure and no file is attached.</summary>
    /// <param name="title">The posting's title.</param>
    /// <param name="company">The company.</param>
    /// <param name="folder">The real path of the folder the build goes in.</param>
    /// <param name="ct">Stops the build.</param>
    Task<ResumeBuild> BuildAsync(string title, string company, string folder, CancellationToken ct);
}

/// <summary>A posting's board, asked whether the posting is still up and what it is called today.</summary>
public interface IPostingCheck
{
    /// <summary>The posting's title when its board still lists it, or null when it does not load or the board is not one this reads.</summary>
    /// <param name="url">The bare posting link, as JobLinkNote.PostingUrl writes it.</param>
    /// <param name="ct">Stops the read.</param>
    Task<string?> LiveTitleAsync(string url, CancellationToken ct);
}

/// <summary>check_aiisms.py, the proofread gate.</summary>
public interface IProseCheck
{
    /// <summary>True when the text comes back clean.</summary>
    /// <param name="text">The text.</param>
    /// <param name="ct">Stops the check.</param>
    Task<bool> CleanAsync(string text, CancellationToken ct);
}

/// <summary>Where a lane's usage is reported.</summary>
public interface IUsageSink
{
    /// <summary>Posts the document; the answer is the line for the DONE note, and a failure never fails the run.</summary>
    /// <param name="document">The usage document.</param>
    /// <param name="ct">Stops the post.</param>
    Task<string> ReportAsync(string document, CancellationToken ct);
}
