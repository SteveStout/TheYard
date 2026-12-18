namespace JobHunt.Application.Features.Jobs;

/// <summary>What one tick handed to the box.</summary>
/// <param name="Items">Roles whose hand-off and first-touch wrapper were written.</param>
/// <param name="PagesFailed">Page items the share would not take; their roles' first touches stand.</param>
/// <param name="Rolled">Roles past the day's cap (PounceCap), written to the day's rolled file and not handed off.</param>
public sealed record HandedOff(int Items, int PagesFailed, int Rolled = 0);

/// <summary>
/// Writes the hand-off and the dispatcher items for each role a tick passed: for every role the JSON first, so no item
/// names a file that is not there, then the wrapper that starts the first touch (PounceHandoff); only once every
/// wrapper is placed, the item that builds each role's 90-day page in shadow (PouncePage). Each item goes under a name
/// the dispatcher does not read and is renamed into place in one step, so none starts from half a file. A page item
/// the share will not take is counted and skipped: it stops no first touch and no other role's page. The mode "off"
/// writes nothing. At most PounceCap's number of roles a Central day are handed off, counted from the day's hand-off
/// files on the share; each role past it is one line of the day's rolled file and waits for the night's picker.
/// </summary>
public static class PounceHandoffs
{
    /// <summary>Writes each role's hand-off and items; answers how many wrappers were written and how many pages failed.</summary>
    /// <param name="store">The job-hunt share.</param>
    /// <param name="passed">The roles the tick passed, each with its title and address.</param>
    /// <param name="mode">Off, dry or live (PounceHandoff.Mode).</param>
    /// <param name="ct">Stops the writes.</param>
    public static async Task<HandedOff> WriteAsync(IMergeStore store, IReadOnlyList<(PounceRole Role, string Title, string Url)> passed, string mode, CancellationToken ct)
    {
        if (mode == PounceHandoff.Off || passed.Count == 0)
        {
            return new HandedOff(0, 0);
        }
        await store.EnsureFolderAsync(PounceHandoff.Folder, ct);
        await store.EnsureFolderAsync(PounceHandoff.Ready, ct);
        var all = passed.Select(p => new CaughtRole(p.Role.Key, p.Role.Company, p.Title, p.Url, p.Role.BandFlag, p.Role.LiveAt, p.Role.LiveKnown, p.Role.BudgetFlag, p.Role.JudgedAt, p.Role.CompanyKey)).ToList();
        var caught = await CappedAsync(store, all, ct);
        int rolled = all.Count - caught.Count;
        foreach (CaughtRole role in caught)
        {
            await store.WriteAsync(PounceHandoff.Path(role), TrackerCsvText.Encode(PounceHandoff.Json(role)), ct);
            await PlaceAsync(store, $"{PounceHandoff.Ready}/.pounce-{role.Key}.tmp", PounceHandoff.Item(role, mode), PounceHandoff.ReadyPath(role), ct);
        }
        int failed = 0;
        foreach (CaughtRole role in caught)
        {
            try
            {
                await PlaceAsync(store, $"{PounceHandoff.Ready}/.pounce90-{role.Key}.tmp", PouncePage.Item(role), PouncePage.ReadyPath(role), ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                failed++;
            }
        }
        return new HandedOff(caught.Count, failed, rolled);
    }

    /// <summary>
    /// The roles inside the day's room, in the order passed; every role past it is appended to the day's rolled file,
    /// its header first when the file is new. A role's day is the Central day it passed.
    /// </summary>
    private static async Task<List<CaughtRole>> CappedAsync(IMergeStore store, List<CaughtRole> roles, CancellationToken ct)
    {
        int cap = PounceCap.Read(await PolicyAsync(store, ct));
        var names = (await store.ListFilesAsync(PounceHandoff.Folder, ct)).Select(f => f.Name).ToList();
        var kept = new List<CaughtRole>();
        foreach (var day in roles.GroupBy(r => DateOnly.FromDateTime(CentralClock.Local(r.PassedAt))))
        {
            int room = Math.Max(0, cap - PounceCap.HandedOn(names, day.Key));
            kept.AddRange(day.Take(room));
            var over = day.Skip(room).ToList();
            if (over.Count > 0)
            {
                await RollAsync(store, day.Key, over, ct);
            }
        }
        return kept;
    }

    // The day's rolled file, its header first when the file is new. It is a record that nothing reads to send, so a share
    // that refuses it never stops the hand-offs inside the cap; the tick still counts the roles rolled.
    private static async Task RollAsync(IMergeStore store, DateOnly day, List<CaughtRole> over, CancellationToken ct)
    {
        string path = PounceCap.RolledPath(day);
        try
        {
            string head = await store.ExistsAsync(path, ct) ? string.Empty : PounceCap.Header + "\n";
            await store.AppendAsync(path, TrackerCsvText.Encode(head + string.Concat(over.Select(r => PounceCap.Line(r) + "\n"))), ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Nothing to undo: the roles past the cap are not handed off either way.
        }
    }

    // policy.json's text, or null when it is not there or the share will not read it: a policy that does not read caps
    // at PounceCap.Default and never stops the hand-off (ADR-125, the addendum on the daily cap).
    private static async Task<string?> PolicyAsync(IMergeStore store, CancellationToken ct)
    {
        try
        {
            return await store.ExistsAsync(PounceCap.PolicyPath, ct) ? TrackerCsvText.Decode(await store.ReadAsync(PounceCap.PolicyPath, ct)) : null;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task PlaceAsync(IMergeStore store, string temp, string text, string path, CancellationToken ct)
    {
        await store.WriteAsync(temp, TrackerCsvText.Encode(text), ct);
        await store.ReplaceAsync(temp, path, ct);
    }
}
