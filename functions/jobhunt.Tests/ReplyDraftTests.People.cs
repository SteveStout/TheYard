using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A LinkedIn relay's reply is answered on LinkedIn, so the placer writes no Gmail draft for it: its text, links built,
/// is made ready to paste and its row reads "linkedin: text ready". And one conversation is one item (OpenReplies): a
/// second message from a person whose item is open joins that item, as Outlook's mail and its "Canceled:" calendar twin
/// did twelve seconds apart in two threads. People, companies and addresses are invented.
/// </summary>
public sealed partial class ReplyDraftTests
{
    private const string Relay = "3404,Ana Ruiz,Quarry Labs,LinkedIn,11/10/2026,hit-reply@linkedin.com,INMAIL\r\n";

    [Fact]
    public async Task A_relay_message_places_nothing_in_Gmail_and_its_text_is_made_ready_for_LinkedIn()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker + Relay);
        var inbox = new Inbox([new Mail1("l1", "u1", "Ana Ruiz <hit-reply@linkedin.com>", "Ana sent you a message", Now.AddMinutes(-5), "Are you open to a call?"), .. Mails()]);
        var writer = new Drafts();
        await new ReplyDrafts(scratch.Store, inbox, writer, new Fixed(Now)).RunAsync(CancellationToken.None);
        string item = scratch.Text(ReplyDraft.ReadyPath("l1"));
        Assert.Contains("the reply text is ready for LinkedIn (J:\\inbox-pass\\reply-drafts\\l1.linkedin.txt)", item, StringComparison.Ordinal);
        Assert.DoesNotContain("a draft waits in that Gmail thread", item, StringComparison.Ordinal);
        scratch.Write(ReplyDraft.DraftPath("l1"), Objective + "\nAna,\n\nGood afternoon!\n\nThank you for writing.\n\nThanks,\nSteve\n");

        var live = await new ReplyDrafts(scratch.Store, inbox, writer, new Fixed(Now.AddMinutes(5))).RunAsync(CancellationToken.None);

        Assert.Empty(writer.Made);
        Assert.Equal(1, live.Placed);
        string ready = scratch.Text(ReplyDraft.LinkedInPath("l1"));
        Assert.StartsWith("Ana,\n\nGood afternoon!", ready, StringComparison.Ordinal);
        Assert.DoesNotContain("OBJECTIVE", ready, StringComparison.Ordinal);
        Assert.Contains("\nPortfolio\nResume -> https://theyard.stevenstout.biz/?view=review&r=", ready, StringComparison.Ordinal);
        Assert.StartsWith("linkedin: text ready ", scratch.Text(ReplyDraft.PlacedPath("l1")), StringComparison.Ordinal);
        Assert.Contains("linkedin: text ready for l1 at inbox-pass/reply-drafts/l1.linkedin.txt, no Gmail draft", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
        Assert.Contains(",Ana Ruiz,,LinkedIn,,u1,", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "link-tokens")))), StringComparison.Ordinal);
        Assert.Equal(ReplyDraftRow.Placed, ReplyDraftRow.FromFiles("l1", new HashSet<string>(["l1.md", "l1.placed"])));
    }

    [Fact]
    public async Task Two_messages_from_one_address_in_two_threads_make_one_item_in_one_pass()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var inbox = new Inbox([
            new Mail1("c1", "w1", "Dana Whitfield <dana@zephyrlabs.com>", "Screen on Tuesday", Now.AddMinutes(-6), "I need to cancel our screen."),
            new Mail1("c2", "w2", "Dana Whitfield <dana@zephyrlabs.com>", "Canceled: Screen on Tuesday", Now.AddMinutes(-6).AddSeconds(12), "This event has been canceled."),
        ]);

        var pass = await new ReplyDrafts(scratch.Store, inbox, null, new Fixed(Now)).RunAsync(CancellationToken.None);

        Assert.Equal((1, 1), (pass.Queued, pass.Already));
        Assert.True(scratch.Has(ReplyDraft.ReadyPath("c1")));
        Assert.False(scratch.Has(ReplyDraft.ReadyPath("c2")));
        Assert.False(scratch.Has(ReplyDraft.Marker("c2")));
        string marker = scratch.Text(ReplyDraft.Marker("c1"));
        Assert.Contains("I need to cancel our screen.\n\n--- also from the same person, to answer in the same draft: message c2, thread w2,", marker, StringComparison.Ordinal);
        Assert.EndsWith("This event has been canceled.\n", marker, StringComparison.Ordinal);
        Assert.Equal(new ThreadReply("w1", "dana@zephyrlabs.com", "Re: Screen on Tuesday", "", ""), ReplyDraft.ReadMarker(marker));
        Assert.StartsWith("joined c1 ", scratch.Text(ReplyDraft.SkippedPath("c2")), StringComparison.Ordinal);
        Assert.Contains("joined c2 to the open item of c1", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);

        var again = await new ReplyDrafts(scratch.Store, inbox, null, new Fixed(Now.AddMinutes(5))).RunAsync(CancellationToken.None);
        Assert.Equal(0, again.Queued);
    }

    [Fact]
    public async Task A_later_message_from_the_same_person_joins_the_open_item_and_one_after_it_is_placed_gets_its_own()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);
        var later = new Mail1("m9", "t9", "Dana Whitfield <dana@zephyrlabs.com>", "One more thing", Now.AddMinutes(30), "Also, the team is remote.");

        var joined = await new ReplyDrafts(scratch.Store, new Inbox([later, .. Mails()]), null, new Fixed(Now.AddMinutes(35))).RunAsync(CancellationToken.None);
        Assert.Equal(0, joined.Queued);
        Assert.Contains("message m9, thread t9", scratch.Text(ReplyDraft.Marker("m1")), StringComparison.Ordinal);

        scratch.Write(ReplyDraft.DraftPath("m1"), Clean);
        await new ReplyDrafts(scratch.Store, Mailbox(), new Drafts(), new Fixed(Now.AddMinutes(40))).RunAsync(CancellationToken.None);
        var after = new Mail1("m10", "t10", "Dana Whitfield <dana@zephyrlabs.com>", "And another", Now.AddMinutes(45), "Thursday is gone.");
        var own = await new ReplyDrafts(scratch.Store, new Inbox([after, .. Mails()]), null, new Fixed(Now.AddMinutes(50))).RunAsync(CancellationToken.None);
        Assert.Equal(1, own.Queued);
        Assert.True(scratch.Has(ReplyDraft.ReadyPath("m10")));
    }

    [Theory]
    [InlineData("hit-reply@linkedin.com", "Ana Ruiz", "hit-reply@linkedin.com", "ana ruiz", true)]
    [InlineData("hit-reply@linkedin.com", "Ana Ruiz", "hit-reply@linkedin.com", "Sam Reed", false)]
    [InlineData("Dana@ZephyrLabs.com", "", "dana@zephyrlabs.com", "Dana W", true)]
    [InlineData("dana@zephyrlabs.com", "Dana", "kim.hot@zephyrlabs.com", "Dana", false)]
    public void A_person_is_the_address_or_on_a_relay_the_display_name(string a, string aName, string b, string bName, bool same) =>
        Assert.Equal(same, OpenReplies.Person(a, aName) == OpenReplies.Person(b, bName));
}
