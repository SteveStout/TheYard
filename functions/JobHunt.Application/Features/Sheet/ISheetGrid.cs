namespace JobHunt.Application.Features.Sheet;

/// <summary>
/// The tracker's Google Sheet as the mirror sees it: Sheet1 read whole, rows added at the end, and one row's
/// columns B to G written again after a fix-&lt;Count&gt; file changed that row in the master. Nothing here can
/// write a display number, clear a cell or delete a row, and SheetMirrorTests holds this port to its three methods.
/// </summary>
public interface ISheetGrid
{
    /// <summary>Sheet1 columns A to G, the header row first, each row as the grid holds it (short rows not padded).</summary>
    Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(CancellationToken ct);

    /// <summary>Adds the rows after the last row of Sheet1, as raw text, inserting rows.</summary>
    Task AppendAsync(IReadOnlyList<IReadOnlyList<string>> rows, CancellationToken ct);

    /// <summary>Writes columns B to G of one Sheet row, as raw text; column A and every other row are left as they are.</summary>
    /// <param name="sheetRow">The row's number on Sheet1, the header being row 1; never the header.</param>
    /// <param name="cells">Person, Company, Communication, Date, Phone/Email and Notes.</param>
    /// <param name="ct">Stops the write.</param>
    Task RewriteAsync(int sheetRow, IReadOnlyList<string> cells, CancellationToken ct);
}
