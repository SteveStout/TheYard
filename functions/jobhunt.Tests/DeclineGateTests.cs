using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>Each gate before a decided no holds with its own reason, in the order the record gives; with none holding, it goes.</summary>
public sealed class DeclineGateTests
{
    private static readonly DateOnly Day = new(2026, 12, 8);

    private static readonly DateTimeOffset At = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);

    private static DeclineCase Case(string address = "pat@gridwise.test") =>
        new("m1", address, "Re: Rust", "Gridwise", false, false, false, null, [], [], Day, null);

    private static DeclineEntry Gone(string id, string address, string company, DateTimeOffset at, string status = DeclineLedger.Sent) =>
        new(at, id, "t", address, "Pat", company, "A", status, "g", "abc123");

    [Fact]
    public void Each_gate_holds_with_its_reason()
    {
        Assert.Null(DeclineGates.First(Case()));
        Assert.StartsWith("not a person", DeclineGates.First(Case("noreply@gridwise.test")), StringComparison.Ordinal);
        Assert.Equal("a LinkedIn relay", DeclineGates.First(Case("hit-reply@linkedin.com")));
        Assert.Equal("blacklisted", DeclineGates.First(Case() with { Blacklisted = true }));
        Assert.Equal("Steve has written in the thread", DeclineGates.First(Case() with { SteveWrote = true }));
        Assert.Equal("a call, interview or submittal on the tracker", DeclineGates.First(Case() with { History = true }));
        Assert.Equal("a decline went to this address before", DeclineGates.First(Case() with { Ledger = [Gone("m0", "pat@gridwise.test", "Other", At.AddDays(-200))] }));
        Assert.Equal("a decline went to this company in 30 days", DeclineGates.First(Case() with { Ledger = [Gone("m0", "sam@gridwise.test", "Gridwise", At.AddDays(-29))] }));
        Assert.Null(DeclineGates.First(Case() with { Ledger = [Gone("m0", "sam@gridwise.test", "Gridwise", At.AddDays(-31))] }));
        Assert.Equal("class A: the quote is not in the message", DeclineGates.First(Case() with { ClassReason = "class A: the quote is not in the message" }));
        Assert.Equal("check: blank, links", DeclineGates.First(Case() with { Checks = ["blank", "links"] }));
        Assert.Equal("no_email_day", DeclineGates.First(Case() with { NoEmailDay = "no_email_day" }));
    }

    [Fact]
    public void Five_gone_today_hold_the_sixth_and_a_held_line_counts_for_nothing()
    {
        var five = Enumerable.Range(1, 5).Select(n => Gone($"m{n + 1}", $"p{n}@f{n}.test", $"F{n}", At)).ToList();
        Assert.Equal("the day's 5 are gone", DeclineGates.First(Case() with { Ledger = five }));
        Assert.Null(DeclineGates.First(Case() with { Ledger = [.. five.Take(4), Gone("m9", "p9@f9.test", "F9", At, DeclineLedger.Held)] }));
    }

    [Fact]
    public void The_first_gate_in_order_is_the_one_logged()
    {
        Assert.Equal("blacklisted", DeclineGates.First(Case() with { Blacklisted = true, SteveWrote = true, ClassReason = "class A", NoEmailDay = "no_email_day" }));
        Assert.Equal("Steve has written in the thread", DeclineGates.First(Case() with { SteveWrote = true, Checks = ["blank"] }));
    }

    [Fact]
    public void A_ledger_line_reads_back_and_a_tab_or_a_break_in_a_cell_cannot_split_it()
    {
        var entry = new DeclineEntry(At, "m1", "t1", "pat@gridwise.test", "Pat\tLane", "Grid\nwise", "B", DeclineLedger.Pending, "", "abc123");
        string line = DeclineLedger.Line(entry);
        Assert.Equal(1, line.Count(c => c == '\n'));
        Assert.Equal(entry with { Name = "Pat Lane", Company = "Grid wise" }, Assert.Single(DeclineLedger.Read(line)));
        Assert.Empty(DeclineLedger.Read("not\ta\tline\n"));
    }

    [Fact]
    public void Each_id_s_newest_line_decides_it_and_only_held_is_not_gone()
    {
        var lines = new[]
        {
            Gone("m1", "a@x.test", "X", At, DeclineLedger.Pending),
            Gone("m1", "a@x.test", "X", At.AddMinutes(1), DeclineLedger.Sent),
            Gone("m2", "b@y.test", "Y", At, DeclineLedger.Held),
            Gone("m3", "c@z.test", "Z", At, DeclineLedger.Missed),
        };
        Assert.Equal(DeclineLedger.Sent, DeclineLedger.Latest(lines)["m1"].Status);
        Assert.Equal(["m1", "m3"], DeclineLedger.Gone(lines).Select(e => e.Id).Order());
    }

    [Fact]
    public void The_paths_are_one_file_a_Central_day_and_one_page_a_would_send()
    {
        Assert.Equal("inbox-pass/declines-sent/2026-12-08.tsv", DeclineLedger.SentPath(Day));
        Assert.Equal("inbox-pass/would-declines/2026-12-08.tsv", DeclineLedger.WouldPath(Day));
        Assert.Equal("inbox-pass/would-declines/2026-12-08/m1.html", DeclineLedger.WouldHtml(Day, "m1"));
        Assert.Equal("inbox-pass/reply-drafts/m1.decline.json", DeclineRequest.Path("m1"));
        Assert.Equal("inbox-pass/reply-drafts/m1.decline.held", DeclineRequest.HeldPath("m1"));
        Assert.Equal("dispatch/ready/12-replydraft-m1-draft.md", ReplyDraft.HeldReadyPath("m1"));
    }

    [Fact]
    public void The_switch_reads_on_only_for_on()
    {
        Assert.Equal("on", DeclineLedger.Mode(" On "));
        Assert.Equal("shadow", DeclineLedger.Mode(null));
        Assert.Equal("shadow", DeclineLedger.Mode("off"));
    }
}
