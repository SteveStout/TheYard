using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// Whether a lane already ran in a slot, and what a second run in the same folder needs first. A lane whose note says HELD
/// never started, so it runs. A lane that stopped on browser_down and named nothing else (<see cref="RunSettlement.BrowserDown"/>)
/// runs again too, but it may have sent before it stopped: its sends are already tracker rows, which keep them off the next
/// worklist, and its own files are renamed "before-&lt;HHmmss&gt;-" so the second run's progress is never read as the first's.
/// Only the invites and messages lanes come back this way: each skips a person a landed click already reached (Pending on
/// the profile, a message from this side in the thread), and a form may not say it was sent, so the apply lane keeps its
/// one run, as do the feed, the network read and the comment line. A held rerun writes HELD.md, so the note stays.
/// </summary>
/// <param name="share">The share.</param>
/// <param name="config">The lanes' models, which name their folders.</param>
/// <param name="time">The clock the renamed files are stamped from.</param>
public sealed class SameSlot(IShare share, ServerConfig config, TimeProvider time)
{
    /// <summary>The first run's files, the note last: a crash between two renames leaves the note that lets the lane run again.</summary>
    private static readonly string[] Records = ["progress.tsv", "stream.jsonl", "worklist.tsv", "DONE.md"];

    /// <summary>True when the lane has a DONE note in this slot and may not run in it again. A dry run never asks.</summary>
    /// <param name="start">The lane, with its day and slot.</param>
    /// <param name="ct">Stops the read.</param>
    public async Task<bool> AlreadyRanAsync(LaneStart start, CancellationToken ct) =>
        !start.Dry && await NoteAsync(start, ct) is { } note && !RunSettlement.Held(note) && !Again(start.Lane, note);

    /// <summary>Renames the records of a run that stopped on browser_down; any other folder is left as it is.</summary>
    /// <param name="start">The lane about to run.</param>
    /// <param name="ct">Stops the renames.</param>
    public async Task SetAsideAsync(LaneStart start, CancellationToken ct)
    {
        if (start.Dry || await NoteAsync(start, ct) is not { } note || !Again(start.Lane, note))
        {
            return;
        }
        string stamp = string.Create(CultureInfo.InvariantCulture, $"before-{RunSlot.Local(time.GetUtcNow()):HHmmss}-");
        foreach (string file in Records)
        {
            if (await share.ExistsAsync($"{Folder(start)}/{file}", ct))
            {
                await share.SetAsideAsync($"{Folder(start)}/{file}", stamp + file, ct);
            }
        }
    }

    private static bool Again(Lane lane, string note) => lane is Lane.Invites or Lane.Messages && RunSettlement.BrowserDown(note);

    private async Task<string?> NoteAsync(LaneStart start, CancellationToken ct) =>
        await share.ExistsAsync($"{Folder(start)}/DONE.md", ct) ? await share.ReadAsync($"{Folder(start)}/DONE.md", ct) : null;

    private string Folder(LaneStart start) => RunSlot.RunFolder(start.Day, start.Lane, config.For(start.Lane).Model, false, start.Slot);
}
