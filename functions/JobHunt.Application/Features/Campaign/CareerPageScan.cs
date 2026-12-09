using System.Text;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The employer pages a recruiter named, read after the board scan in the same 1 o'clock hour, so a role only a
/// recruiter brought is seen: every page in nightly/careerpages.tsv once, kept as postings of the kind employer-page
/// with the company's name as the board token, so the picker's gates apply to them as to any posting. A company's pages
/// are kept together, so a role gone from its page is closed; a company with a page that did not answer is left as it
/// was. Nothing runs until the table's Source check takes employer-page (the schema is published by hand, ADR-040), and
/// the scan stops starting companies at <see cref="Budget"/> so the hour stays inside the host's ten minutes.
/// </summary>
public sealed class CareerPageScan(IShareReader share, IPageReader pages, IBoardReader boards, IPostingBook postings, TimeProvider time)
{
    /// <summary>How long the scan keeps starting companies, after the board scan's eight minutes.</summary>
    public TimeSpan Budget { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How the scan waits between a company's tries (<see cref="BoardScan.Waits"/>); null waits on the clock.</summary>
    public Func<TimeSpan, CancellationToken, Task>? Wait { get; init; }

    /// <summary>Reads every page once and answers the part's line: counts only.</summary>
    public async Task<string> RunAsync(CancellationToken ct)
    {
        if (!await share.ExistsAsync(CareerPages.File, ct))
        {
            return "pages: no file";
        }
        if (!await postings.ReadyAsync(ct) || !await postings.TakesAsync(CareerPages.Kind, ct))
        {
            return "pages blocked: no_kind";
        }
        long started = time.GetTimestamp();
        var (rows, unread) = CareerPages.Parse(Encoding.UTF8.GetString(await share.ReadAsync(CareerPages.File, ct)));
        var tally = new BoardScan.Tally();
        var skipped = new List<string>();
        int roles = 0, notOne = 0, left = 0, tried = 0;
        foreach (var company in rows.GroupBy(r => r.Company, StringComparer.OrdinalIgnoreCase))
        {
            if (time.GetElapsedTime(started) >= Budget)
            {
                left++;
                continue;
            }
            var found = new List<BoardPosting>();
            bool answered = true;
            foreach (var row in company)
            {
                if (await ReadAsync(row.Page, ct) is not { } read)
                {
                    answered = false;
                    break;
                }
                notOne += read.Count == 0 ? 1 : 0;
                found.AddRange(read);
            }
            if (!answered)
            {
                tally.Failed++;
                continue;
            }
            roles += found.Count;
            var now = time.GetUtcNow();
            var board = new BoardCompany(0, CareerPages.Kind, company.First().Company);
            tried++;
            if (await BoardScan.TriedAsync((counts, token) => BoardScan.KeepOnceAsync(postings, now, board, found, counts, token), tally, ex => postings.Transient(ex), Wait ?? BoardScan.Clock(time), ct) is { } error)
            {
                skipped.Add($"{board.Token} ({error})");
            }
        }
        return (skipped.Count > 0 && skipped.Count == tried ? "FAILED: every company skipped, " : "") + $"pages: {rows.Count} pages, {roles} roles, {notOne} not one role, {unread} unread rows, postings_new {tally.New}, postings_changed {tally.Changed}, postings_closed {tally.Closed}, pages_failed {tally.Failed}"
            + (left > 0 ? $", {left} left at the {Budget.TotalSeconds:0}-second budget" : "") + BoardScan.Skipped(skipped);
    }

    /// <summary>A page's roles: a board's engineering titles, the one role a page states, none, or null when it did not answer.</summary>
    private async Task<IReadOnlyList<BoardPosting>?> ReadAsync(Uri page, CancellationToken ct)
    {
        if (CareerPages.Board(page) is { } board)
        {
            return await boards.PostingsAsync(board.Kind, board.Token, ct) is { } listed
                ? [.. listed.Where(p => p.Id.Length > 0 && CareerPages.Keeps(p.Title)).Select(p => p with { Id = board.Kind + "-" + p.Id })]
                : null;
        }
        if (await pages.ReadAsync(page, ct) is not { } html)
        {
            return null;
        }
        return CareerPages.Role(html, page) is { } role ? [new BoardPosting(role.Title, role.Text, null) { Id = role.Id, Url = role.Url }] : [];
    }
}
