using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// What happens after a reconnect leaves: a send Sent never shows is settled the next day, sent once more, and a second
/// miss becomes a draft in its thread and one not-working line the card says; a week-old shadow draft nobody touched
/// is deleted and its row closed, one Steve edited is kept; the dry run reaches neither port and changes no row, and a
/// replay shaped like the morning of the switch gives the review's counts as of the morning and as of now.
/// </summary>
public sealed class ReconnectRetryTests : IDisposable
{
    private static readonly DateTimeOffset Tuesday = ReconnectWorld.Monday.AddDays(1);

    private readonly ReconnectWorld _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public async Task A_pending_row_is_settled_on_a_Tuesday_retried_once_and_a_second_miss_leaves_a_draft_and_the_not_working_line()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        _w.Mail.Missing = true;
        await _w.MondayAsync();
        Assert.Equal(Reconnects.Pending, _w.Rows.Store["pat@acme.example.com"].DraftId);

        var settled = await _w.Reconnects(SendMode.On, Tuesday).SettleAsync(DateOnly.FromDateTime(CentralClock.Local(Tuesday)), await _w.Rows.OpenAsync(CancellationToken.None), Tuesday, CancellationToken.None);

        Assert.Equal(2, _w.Mail.Sent.Count);  // the Monday send and the one retry, nothing more
        Assert.Equal(["pat@acme.example.com: sent twice, not in Sent"], settled.Failed);
        var row = _w.Rows.Store["pat@acme.example.com"];
        Assert.Equal((ConversationState.Drafted, "r-1"), (row.State, row.DraftId));
        Assert.Equal(("t-1", _w.Mail.Sent[1].Text), (_w.Drafts.Written[0].ThreadId, _w.Drafts.Written[0].Text));
        Assert.Equal("2026-11-24\tPat Lee\tAcme\tsent twice, not in Sent\n", _w.Read(NetworkFiles.NotWorking));
        Assert.Equal(TodayCard.ReconnectNotWorkingPath, NetworkFiles.NotWorking);
        Assert.Equal(["NOT WORKING: reconnect to Pat Lee, Acme did not send twice. Tried: the send and one retry. Needs you: send the draft in that thread, or delete it."],
            TodayCard.ReconnectNotWorking(_w.Read(NetworkFiles.NotWorking), new DateOnly(2026, 11, 25)));
        Assert.Empty(TodayCard.ReconnectNotWorking(_w.Read(NetworkFiles.NotWorking), new DateOnly(2026, 12, 2)));
    }

    [Fact]
    public async Task A_retry_that_goes_is_stamped_and_recorded_like_any_send()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        _w.Mail.NotInSent.Add("s-1");
        await _w.MondayAsync();

        await _w.Reconnects(SendMode.On, Tuesday).SettleAsync(new DateOnly(2026, 11, 24), await _w.Rows.OpenAsync(CancellationToken.None), Tuesday, CancellationToken.None);

        Assert.Equal("sent:s-2", _w.Rows.Store["pat@acme.example.com"].DraftId);
        Assert.Empty(_w.Drafts.Written);
        Assert.StartsWith("06:00\tPat Lee\tAcme\tpat@acme.example.com\tt-1\ts-2\t", _w.Read("networklog/sent/2026-11-24.tsv"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_seven_day_old_unedited_shadow_draft_is_deleted_and_its_row_closed_while_an_edited_one_is_kept()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        await _w.AddAsync(ReconnectWorld.Due("sam@beta.example.org", 2, company: "Beta", first: "Sam"));
        await _w.MondayAsync(SendMode.Shadow);
        _w.Drafts.Html["r-2"] = _w.Drafts.Written[1].Html.Replace("Sam,", "Sam, hello again,", StringComparison.Ordinal);
        var week = ReconnectWorld.Monday.AddDays(7);

        int closed = await new ShadowDrafts(_w.Rows, _w.Drafts, _w.Share).RetireAsync(await _w.Rows.OpenAsync(CancellationToken.None), week, CancellationToken.None);

        Assert.Equal(1, closed);
        Assert.Equal(["r-1"], _w.Drafts.Deleted);
        Assert.Equal((ConversationState.Closed, ShadowDrafts.Reason), (_w.Rows.Store["pat@acme.example.com"].State, _w.Rows.Store["pat@acme.example.com"].CloseReason));
        Assert.Equal(ConversationState.Drafted, _w.Rows.Store["sam@beta.example.org"].State);
        Assert.Equal(0, await new ShadowDrafts(_w.Rows, _w.Drafts, _w.Share).RetireAsync(await _w.Rows.OpenAsync(CancellationToken.None), week.AddDays(-1), CancellationToken.None));
    }

    [Fact]
    public async Task The_dry_run_reaches_neither_port_and_changes_no_row()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        await _w.MondayAsync(SendMode.Shadow);
        var before = _w.Rows.Store.Values.OrderBy(r => r.Id).ToList();
        int written = _w.Drafts.Written.Count;

        var result = await new ReconnectDryRun(_w.Rows, _w.Gmail, _w.Share).RunAsync([ReconnectWorld.Day], morning: true, ReconnectWorld.Monday.AddHours(4), CancellationToken.None);

        Assert.True(Assert.Single(result.Rows).WouldSend);
        Assert.Equal(before, _w.Rows.Store.Values.OrderBy(r => r.Id).ToList());
        Assert.Equal(written, _w.Drafts.Written.Count);
        Assert.Empty(_w.Mail.Sent);
        Assert.Single(Directory.GetFiles(Path.Combine(_w.Root, "inbox", "link-tokens")));  // the shadow draft's code only
        Assert.StartsWith("Day\tPerson\tCompany\tAddress\tVerdict\tReasons\tThread\n2026-11-23\tPat Lee\tAcme\tpat@acme.example.com\twould send\t\tt-1\n", _w.Read(result.Path), StringComparison.Ordinal);
        Assert.Equal((DateOnly.FromDateTime(CentralClock.Local(ReconnectDryRun.Morning(ReconnectWorld.Day))), 6), (ReconnectWorld.Day, CentralClock.Local(ReconnectDryRun.Morning(ReconnectWorld.Day)).Hour));
        Assert.Equal((true, false, (bool?)null), (NetworkDryRun.AsOf("morning"), NetworkDryRun.AsOf(" NOW "), NetworkDryRun.AsOf("noon")));
        Assert.Equal([new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 30)], NetworkDryRun.Days("2026-11-23, 2026-11-30"));
        Assert.Null(NetworkDryRun.Days("2026-11-23,monday"));
    }

    [Fact]
    public async Task A_replay_shaped_like_the_morning_of_the_switch_gives_seven_and_one_as_of_the_morning_and_none_as_of_now()
    {
        var second = new DateOnly(2026, 11, 30);
        var handSent = ReconnectWorld.Monday.AddDays(7).AddHours(3.8);  // 09:48 Central on the second Monday
        var now = ReconnectWorld.Monday.AddDays(7).AddHours(4.5);
        var first = new List<Conversation>();
        for (int i = 1; i <= 5; i++)
        {
            first.Add(await _w.AddAsync(ReconnectWorld.Due($"p{i}@c{i}.example.com", i, company: $"C{i}", first: $"P{i}")));
        }
        first.Add(await _w.AddAsync(ReconnectWorld.Due("hrconnect@c6.example.net", 6, company: "C6", first: "HRConnect")));
        var later = new List<Conversation>
        {
            await _w.AddAsync(ReconnectWorld.Due("q1@c1.example.com", 7, company: "C1", first: "Quinn", daysAgo: 26 - 7)),
            await _w.AddAsync(ReconnectWorld.Due("q2@c7.example.org", 8, company: "C7", first: "Quill", daysAgo: 26 - 7)),
            await _w.AddAsync(ReconnectWorld.Due("x@blocked.example.org", 9, company: "Blocked", first: "Xan", daysAgo: 26 - 7)),
            await _w.AddAsync(ReconnectWorld.Due("r@c8.example.net", 10, company: "C8", first: "Rae", daysAgo: 26 - 7)),
            await _w.AddAsync(ReconnectWorld.Due("z.lee@gmail.com", 11, company: "C9", first: "Zed", daysAgo: 26 - 7)),
        };
        _w.Write(Blacklist.File, "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n| 2026-11-01 | ALL OF BLOCKED (company-wide) | any @blocked.example.org | Blocked | x | y |\n");
        _w.Write(MergePaths.Master, "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n9,Rae Lee,C8,Email,11/20/2026,r@c8.example.net,RED FLAG: RED\r\n");
        _w.Write(NetworkFiles.WouldSendsIndex(ReconnectWorld.Day), string.Concat(first.Select(r => $"{r.ThreadIds[0]}.html\t{r.FullName}\t{r.Email}\tRe: Platform role\n")));
        _w.Write(NetworkFiles.WouldSendsIndex(second), string.Concat(later.Select(r => $"{r.ThreadIds[0]}.html\t{r.FullName}\t{r.Email}\tRe: Platform role\n")));
        foreach (var row in first.Take(5).Append(later[1]))
        {
            _w.Add(row.ThreadIds[0], ReconnectWorld.Steve(handSent));  // the six Steve sent by hand that morning
        }
        var run = new ReconnectDryRun(_w.Rows, _w.Gmail, _w.Share);

        var morning = await run.RunAsync([ReconnectWorld.Day, second], morning: true, now, CancellationToken.None);
        var asNow = await run.RunAsync([ReconnectWorld.Day, second], morning: false, now, CancellationToken.None);

        var eight = first.Concat(later.Take(2)).Select(r => r.Email).ToHashSet(StringComparer.Ordinal);
        Assert.Equal((7, 1), (morning.Rows.Count(r => eight.Contains(r.Address) && r.WouldSend), morning.Rows.Count(r => eight.Contains(r.Address) && !r.WouldSend)));
        Assert.Equal((0, 8), (asNow.Rows.Count(r => eight.Contains(r.Address) && r.WouldSend), asNow.Rows.Count(r => eight.Contains(r.Address) && !r.WouldSend)));
        Assert.Equal(["shared inbox"], morning.Rows.Single(r => r.Address == "hrconnect@c6.example.net").Reasons);
        Assert.Contains("company today", asNow.Rows.Single(r => r.Address == "q1@c1.example.com").Reasons);
        Assert.All(asNow.Rows.Where(r => r.Address.StartsWith('p') || r.Address == "q2@c7.example.org"), r => Assert.Contains("within 21 days", r.Reasons));
        foreach (var report in new[] { morning, asNow })
        {
            Assert.Equal(["blacklist"], report.Rows.Single(r => r.Address == "x@blocked.example.org").Reasons);
            Assert.Equal(["red flag"], report.Rows.Single(r => r.Address == "r@c8.example.net").Reasons);
            Assert.Equal(["personal address"], report.Rows.Single(r => r.Address == "z.lee@gmail.com").Reasons);
        }
        Assert.Empty(_w.Mail.Sent);
        Assert.Empty(_w.Drafts.Written);
    }
}
