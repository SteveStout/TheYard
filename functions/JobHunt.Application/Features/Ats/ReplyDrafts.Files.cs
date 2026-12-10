namespace JobHunt.Application.Features.Ats;

/// <summary>The reply pass's writes to the share and its rows: the folder made once, a read-through row, and a decision's row.</summary>
public sealed partial class ReplyDrafts
{
    private bool folderMade;

    /// <summary>Makes the reply-drafts folder once a pass, and only when the pass writes into it: a pass the rows settle writes nothing.</summary>
    private async Task EnsureFolderAsync(CancellationToken ct)
    {
        if (!folderMade)
        {
            await store.EnsureFolderAsync(ReplyDraft.Folder, ct);
            folderMade = true;
        }
    }

    /// <summary>An id its files settled that has no row yet gets one, so the next pass settles it from the row.</summary>
    private async Task ReadThroughAsync(string id, string? thread, string status, HashSet<string> withRow, DateTimeOffset now, CancellationToken ct)
    {
        if (Rows is not null && !withRow.Contains(id))
        {
            await NoteAsync(new ReplyDraftRow(id, thread, status), now, ct);
            withRow.Add(id);
        }
    }

    /// <summary>Writes a decision's row when the rows are on; the file it sits beside is already written.</summary>
    private Task NoteAsync(ReplyDraftRow row, DateTimeOffset now, CancellationToken ct) => Rows?.NoteAsync(row, now, ct) ?? Task.CompletedTask;
}
