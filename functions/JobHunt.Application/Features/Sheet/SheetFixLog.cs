using System.Globalization;

namespace JobHunt.Application.Features.Sheet;

/// <summary>
/// The merger's FIXED lines the Sheet mirror has not read yet. merge.log only grows and holds months of lines, so the
/// mirror keeps how far it has read (<see cref="Cursor"/>, a byte offset) and asks the share for the bytes after it only
/// when the log is longer; a line still being written, with no line end yet, waits for the next pass. With no offset kept
/// yet the first pass starts at the log's end, so the fixes from before the mirror read the log are not replayed. A log
/// shorter than the offset was started again and is read from its start.
/// </summary>
public sealed class SheetFixLog(IMergeStore store)
{
    /// <summary>How far into merge.log the mirror has read, in bytes.</summary>
    public const string Cursor = SheetMirror.Folder + "/fixes-read.txt";

    /// <summary>The fixed Counts in merge.log after the kept offset, and the offset after the last whole line read.</summary>
    /// <param name="ct">Stops the read.</param>
    public async Task<SheetFixRead> ReadAsync(CancellationToken ct)
    {
        long length = (await store.StatAsync(MergePaths.Log, ct))?.Length ?? 0;
        long? kept = await KeptAsync(ct);
        if (kept is null)
        {
            return new SheetFixRead([], null, length);
        }
        long from = kept.Value > length ? 0 : kept.Value;
        if (from == length)
        {
            return new SheetFixRead([], kept, from);
        }
        byte[] tail = await store.ReadFromAsync(MergePaths.Log, from, ct);
        int whole = Array.LastIndexOf(tail, (byte)'\n') + 1;
        return new SheetFixRead(SheetFixes.FixedCounts(TrackerCsvText.Decode(tail[..whole])), kept, from + whole);
    }

    /// <summary>Keeps the offset the next pass reads from, when it moved.</summary>
    /// <param name="read">What <see cref="ReadAsync"/> gave back.</param>
    /// <param name="ct">Stops the write.</param>
    public async Task KeepAsync(SheetFixRead read, CancellationToken ct)
    {
        if (read.Kept != read.Next)
        {
            await store.WriteAsync(Cursor, TrackerCsvText.Encode(read.Next.ToString(CultureInfo.InvariantCulture)), ct);
        }
    }

    private async Task<long?> KeptAsync(CancellationToken ct) =>
        await store.ExistsAsync(Cursor, ct)
        && long.TryParse(TrackerCsvText.Decode(await store.ReadAsync(Cursor, ct)).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long offset)
            ? offset
            : null;
}

/// <summary>One read of merge.log's new lines.</summary>
/// <param name="Counts">The Counts the FIXED lines in them name.</param>
/// <param name="Kept">The offset kept before the read, or null when none was.</param>
/// <param name="Next">The offset after the last whole line read, where the next pass starts.</param>
public sealed record SheetFixRead(IReadOnlyList<string> Counts, long? Kept, long Next);
