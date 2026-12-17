namespace JobHunt.Application.Features.Ats;

/// <summary>A message the reply pass settled, as its row in jobhunt.ReplyDrafts: no message text and no draft text.</summary>
/// <param name="MessageId">The Gmail message id.</param>
/// <param name="ThreadId">The Gmail thread id, when the pass knows it.</param>
/// <param name="Status">One of <see cref="ReplyDraftRow.Skipped"/>, <see cref="ReplyDraftRow.Queued"/>, <see cref="ReplyDraftRow.Placed"/> or <see cref="ReplyDraftRow.Stale"/>.</param>
/// <param name="Reason">Why it was skipped or went stale, or null.</param>
/// <param name="DraftId">Gmail's draft id once placed, or null.</param>
public sealed record ReplyDraftRow(string MessageId, string? ThreadId, string Status, string? Reason = null, string? DraftId = null)
{
    /// <summary>On a thread the tracker does not know: no item and no draft.</summary>
    public const string Skipped = "skipped";

    /// <summary>Its marker and dispatcher item are written.</summary>
    public const string Queued = "queued";

    /// <summary>Its draft is in the Gmail thread, not sent.</summary>
    public const string Placed = "placed";

    /// <summary>The thread changed before the draft was placed, so it never will be.</summary>
    public const string Stale = "stale";

    /// <summary>The widest message id the table's key holds (varchar(32)).</summary>
    public static readonly int IdWidth = 32;

    /// <summary>Whether a name can be a Gmail message id: letters and digits only, no wider than the table's key.</summary>
    public static bool IsMessageId(string id) => id.Length > 0 && id.Length <= IdWidth && id.All(char.IsAsciiLetterOrDigit);

    /// <summary>
    /// What the share's files say of a message, by their names in the folder: a skipped file, then placed, then stale,
    /// then the marker; null when the folder holds none of them.
    /// </summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="names">The names the reply-drafts folder holds.</param>
    public static string? FromFiles(string id, IReadOnlySet<string> names) =>
        names.Contains($"{id}.skipped") ? Skipped
        : names.Contains($"{id}.placed") ? Placed
        : names.Contains($"{id}.stale") ? Stale
        : names.Contains($"{id}.md") ? Queued
        : null;
}

/// <summary>The reply pass's rows: whether the table is there, the rows of some ids, and one row written or moved.</summary>
public interface IReplyDraftRows
{
    /// <summary>True when jobhunt.ReplyDrafts exists.</summary>
    Task<bool> ReadyAsync(CancellationToken ct);

    /// <summary>The rows of these ids; an id with no row is left out.</summary>
    Task<IReadOnlyList<ReplyDraftRow>> FindAsync(IReadOnlyCollection<string> ids, CancellationToken ct);

    /// <summary>Every row still queued: its item is in the dispatcher's queue and its draft is not placed or stale yet.</summary>
    Task<IReadOnlyList<ReplyDraftRow>> QueuedAsync(CancellationToken ct);

    /// <summary>Writes the id's row, or moves it to this status, keeping a thread or draft id this row leaves null.</summary>
    Task UpsertAsync(ReplyDraftRow row, DateTimeOffset at, CancellationToken ct);
}

/// <summary>
/// The table is the switch: asked once a process, and while it is absent asked again once an hour, so the pass runs
/// on its files alone until the table is published and needs no setting to start writing rows.
/// </summary>
/// <param name="again">How long an absent answer is kept.</param>
public sealed class ReplyDraftSwitch(TimeSpan again)
{
    private bool present;
    private DateTimeOffset? askedAt;

    /// <summary>True once the table has been seen; an answer of absent is kept for <paramref name="again"/>.</summary>
    /// <param name="ask">Asks the store whether the table exists.</param>
    /// <param name="now">Now.</param>
    /// <param name="ct">Cancellation.</param>
    public async Task<bool> PresentAsync(Func<CancellationToken, Task<bool>> ask, DateTimeOffset now, CancellationToken ct)
    {
        if (present)
        {
            return true;
        }
        if (askedAt is { } at && now - at < again)
        {
            return false;
        }
        askedAt = now;
        present = await ask(ct);
        return present;
    }
}

/// <summary>
/// The reply pass's rows, which decide: an id with a row is settled by it and costs the share nothing, a draft is looked
/// for only while its row is queued, and an id with no row is decided from its files as before and then given its row
/// (read through). Why: deciding from the files asked the share once or twice for each of up to fifty ids and two or
/// three times for every draft ever written, every five minutes, an estimated 29,000 to 72,000 property reads a day
/// (11/28 audit), where the rows answer the same question from one query. The rows ran beside the files for 1,407
/// ticks from 16:15 UTC 11/23 to 07:45 CST 11/28 with every tick clean (mismatch=0, sql_error=0) before they were
/// let decide. A SQL error never fails the pass: it is counted, the rest of the pass asks SQL nothing more, and the
/// pass falls back to its files.
/// </summary>
/// <param name="rows">The rows.</param>
public sealed class ReplyDraftLedger(IReplyDraftRows rows)
{
    private bool broken;

    /// <summary>The window's ids that have a row at the end of the pass, or 0 after a SQL error.</summary>
    public int Rows { get; private set; }

    /// <summary>Rows the files contradicted where the pass read both: a queued row whose draft the files say is placed or stale.</summary>
    public int Mismatch { get; private set; }

    /// <summary>SQL calls that failed; after the first the pass asks SQL nothing more.</summary>
    public int SqlErrors { get; private set; }

    /// <summary>True once a SQL call failed: the pass then decides from its files alone.</summary>
    public bool Broken => broken;

    /// <summary>The first SQL failure of the pass, for the run's warning line, or null. Why kept: a counted error with no text left a failing firing to be guessed at.</summary>
    public Exception? FirstError { get; private set; }

    /// <summary>Writes one decision's row. A LinkedIn conversation's id is wider than the thread column, which holds Gmail's, so its row has none: the marker keeps it.</summary>
    public Task NoteAsync(ReplyDraftRow row, DateTimeOffset at, CancellationToken ct) =>
        GuardAsync(token => rows.UpsertAsync(row.ThreadId?.Length > ReplyDraftRow.IdWidth ? row with { ThreadId = null } : row, at, token), ct);

    /// <summary>The rows of these ids by id, or null when SQL failed.</summary>
    public async Task<IReadOnlyDictionary<string, ReplyDraftRow>?> FindAsync(IReadOnlyCollection<string> ids, CancellationToken ct)
    {
        IReadOnlyList<ReplyDraftRow>? found = null;
        await GuardAsync(async token => found = await rows.FindAsync(ids, token), ct);
        return found?.ToDictionary(r => r.MessageId, StringComparer.Ordinal);
    }

    /// <summary>The queued rows, or null when SQL failed.</summary>
    public async Task<IReadOnlyList<ReplyDraftRow>?> QueuedAsync(CancellationToken ct)
    {
        IReadOnlyList<ReplyDraftRow>? found = null;
        await GuardAsync(async token => found = await rows.QueuedAsync(token), ct);
        return found;
    }

    /// <summary>Counts a row the files contradicted.</summary>
    public void Mismatched() => Mismatch++;

    /// <summary>Sets how many of the window's ids end the pass with a row.</summary>
    public void Settle(int withRow) => Rows = broken ? 0 : withRow;

    private async Task GuardAsync(Func<CancellationToken, Task> call, CancellationToken ct)
    {
        if (broken)
        {
            return;
        }
        try
        {
            await call(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            SqlErrors++;
            broken = true;
            FirstError ??= ex;
        }
    }
}
