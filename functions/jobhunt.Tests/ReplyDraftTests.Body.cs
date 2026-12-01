using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// What of a written draft reaches Gmail (ReplyDraftBody, the placer): only the greeting onward, never the OBJECTIVE or
/// NO-LINKS lines above it; the Portfolio block built by code under one new code, between the last paragraph and the
/// sign-off, unless NO-LINKS names the carve-out; and a draft that holds a note to Steve, an OBJECTIVE line, a typed
/// portfolio or google.com/url address, or a sign-off other than Thanks and Steve is refused with its reason, written again
/// once, and closed unplaced the second time. People, companies and addresses are invented.
/// </summary>
public sealed partial class ReplyDraftTests
{
    private const string Objective = "OBJECTIVE: \"these messages should open doors\": a next step on the platform seat\n";

    private const string Clean = Objective + "\nDana,\n\nGood afternoon!\n\nThursday works for the Remote Staff Software Engineer role.\n\nCould you send the invite for **Thursday at 2 PM Central**?\n\nThanks,\nSteve\n";

    // Every defect of the four 11/30 drafts in one file: the objective line, a typed link block, a note to Steve and "Steven".
    private const string AllFour = Objective + "\nDana,\n\nThursday works.\n\n[Note to Steve: confirm the rate first]\n\nResume: https://theyard.stevenstout.biz/?view=review\nLinkedIn: https://www.linkedin.com/in/stevenwstout\n\nThanks,\nSteven\n";

    [Fact]
    public void Only_the_greeting_onward_is_placed_and_the_block_carries_one_code_on_all_seven_links()
    {
        var reply = ReplyDraftBody.Read(Clean)!;
        Assert.Null(reply.Refused);
        Assert.False(reply.NoLinks);
        var mail = ReplyDraftBody.Mail(reply, "abc123");

        Assert.StartsWith("Dana,\n\nGood afternoon!\n", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("OBJECTIVE", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("OBJECTIVE", mail.Html, StringComparison.Ordinal);
        Assert.EndsWith("Thursday at 2 PM Central?\n\nPortfolio\n" + string.Join("\n", Portfolio.Links("abc123").Select(l => $"{l.Label} -> {l.Url}")) + "\n\nThanks,\nSteve", mail.Text, StringComparison.Ordinal);
        Assert.StartsWith("<div>Dana,</div><div><br></div><div>Good afternoon!</div>", mail.Html, StringComparison.Ordinal);
        Assert.Contains("<div>Could you send the invite for <b>Thursday at 2 PM Central</b>?</div><div><br></div><div><b>Portfolio</b></div><ul>", mail.Html, StringComparison.Ordinal);
        Assert.EndsWith("</ul><div><br></div><div>Thanks,</div><div>Steve</div>", mail.Html, StringComparison.Ordinal);
        Assert.Equal(7, mail.Html.Split("<li><a href=").Length - 1);
        Assert.Equal(7, mail.Html.Split("r=abc123").Length - 1);
        Assert.DoesNotContain(">http", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("**", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_no_links_line_naming_the_carve_out_places_the_draft_with_no_block()
    {
        var reply = ReplyDraftBody.Read("NO-LINKS: the 10/29 logistics carve-out, a day-before confirmation\n" + Clean)!;
        Assert.True(reply.NoLinks);
        var mail = ReplyDraftBody.Mail(reply, null);
        Assert.DoesNotContain("Portfolio", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("<ul>", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("NO-LINKS", mail.Text, StringComparison.Ordinal);
        Assert.EndsWith("2 PM Central?\n\nThanks,\nSteve", mail.Text, StringComparison.Ordinal);
        Assert.False(ReplyDraftBody.Read("NO-LINKS: he has them\n" + Clean)!.NoLinks);
    }

    [Theory]
    [InlineData("[Note to Steve: Is the rate in the banks? It is not.]", "no greeting")]
    [InlineData(Objective + "\nDana,\n\nThursday works.\n\n[Note to Steve: confirm the rate]\n\nThanks,\nSteve", "note in body")]
    [InlineData("Dana,\n\nThursday works. [steve: which day?]\n\nThanks,\nSteve", "note in body")]
    [InlineData("Dana,\n\nOBJECTIVE: \"open doors\"\n\nThursday works.\n\nThanks,\nSteve", "note in body")]
    [InlineData("Dana,\n\nThursday works.\nResume: https://theyard.stevenstout.biz/?view=review&r=abc123\n\nThanks,\nSteve", "links in body")]
    [InlineData("Dana,\n\nThursday works. See linkedin.com/in/stevenwstout\n\nThanks,\nSteve", "links in body")]
    [InlineData("Dana,\n\nThursday works. https://www.google.com/url?q=https://example.test\n\nThanks,\nSteve", "links in body")]
    [InlineData("Dana,\n\nThursday works.\n\nThanks,\nSteven", "sign-off")]
    [InlineData("Dana,\n\nThursday works.\n\nThanks,\nSteven Stout", "sign-off")]
    [InlineData("Dana,\n\nThursday works.\n\nSteve", "sign-off")]
    [InlineData("Dana,\n\nThursday works.\n\nThanks,\nSteve\nP.S. one more thing", "sign-off")]
    [InlineData(AllFour, "note in body")]
    public void A_draft_is_refused_with_its_reason(string draft, string reason) =>
        Assert.Equal(reason, ReplyDraftBody.Read(draft)!.Refused);

    [Fact]
    public async Task A_draft_with_all_four_defects_never_reaches_Gmail_is_written_again_once_and_closes_on_the_second_refusal()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);
        scratch.Write(ReplyDraft.DraftPath("m1"), AllFour);
        var writer = new Drafts();

        var first = await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now.AddMinutes(5))).RunAsync(CancellationToken.None);

        Assert.Equal(0, first.Placed);
        Assert.Empty(writer.Made);
        Assert.False(scratch.Has(ReplyDraft.DraftPath("m1")));
        Assert.Equal(AllFour, scratch.Text(ReplyDraft.RefusedPath("m1")));
        string fix = scratch.Text("dispatch/ready/12-replydraft-m1-fix.md");
        Assert.StartsWith("Fix: needs fix: note in body\nLane: replydraft-m1-fix\n", fix, StringComparison.Ordinal);
        Assert.Contains("kept at /mnt/j/inbox-pass/reply-drafts/m1.refused", fix, StringComparison.Ordinal);
        Assert.Contains("Append no TODAY.md line", fix, StringComparison.Ordinal);
        Assert.Contains("needs fix: note in body, the draft for m1 was not placed", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
        Assert.False(scratch.Has(ReplyDraft.StalePath("m1")));

        await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now.AddMinutes(7))).RunAsync(CancellationToken.None);
        Assert.Empty(writer.Made);

        scratch.Write(ReplyDraft.DraftPath("m1"), "Dana,\n\nThursday works.\n\nThanks,\nSteven\n");
        await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now.AddMinutes(10))).RunAsync(CancellationToken.None);

        Assert.Empty(writer.Made);
        Assert.StartsWith("not placed: sign-off ", scratch.Text(ReplyDraft.StalePath("m1")), StringComparison.Ordinal);
        Assert.Contains("not placed: sign-off, the draft for m1 was refused a second time", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
        Assert.False(scratch.Has("dispatch/ready/12-replydraft-m1-fix-fix.md"));
    }

    [Fact]
    public async Task A_clean_draft_is_placed_without_its_objective_with_the_block_built_and_its_code_spooled_as_ReplyDraft()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);
        scratch.Write(ReplyDraft.DraftPath("m1"), Clean);
        var writer = new Drafts();

        var live = await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now.AddMinutes(5))).RunAsync(CancellationToken.None);

        Assert.Equal(1, live.Placed);
        var mail = Assert.Single(writer.Mails);
        Assert.StartsWith("Dana,\n", mail.Text, StringComparison.Ordinal);
        string code = Coded().Match(mail.Text).Value[2..];
        Assert.Equal(ReplyDraftBody.Mail(ReplyDraftBody.Read(Clean)!, code), mail);
        string spool = Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "link-tokens")));
        Assert.EndsWith($"-ReplyDraft-{code}.csv", spool, StringComparison.Ordinal);
        Assert.Contains($"{code},Dana Whitfield,,Email,,t1,", File.ReadAllText(spool), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_no_links_draft_is_placed_with_no_block_and_mints_no_code()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);
        scratch.Write(ReplyDraft.DraftPath("m1"), "NO-LINKS: the 10/29 logistics carve-out, a day-before confirmation\n" + Clean);
        var writer = new Drafts();

        await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now.AddMinutes(5))).RunAsync(CancellationToken.None);

        Assert.DoesNotContain("Portfolio", Assert.Single(writer.Mails).Text, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(scratch.Root, "inbox", "link-tokens")));
    }

    [Fact]
    public async Task An_item_closed_with_no_reply_writes_no_draft_and_nothing_is_placed()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);
        var writer = new Drafts();

        var live = await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now.AddMinutes(5))).RunAsync(CancellationToken.None);

        Assert.Equal(0, live.Placed);
        Assert.Empty(writer.Made);
        Assert.False(scratch.Has(ReplyDraft.PlacedPath("m1")));
        Assert.Contains("close with the DONE note saying `no reply: <reason>`", scratch.Text(ReplyDraft.ReadyPath("m1")), StringComparison.Ordinal);
    }
}
