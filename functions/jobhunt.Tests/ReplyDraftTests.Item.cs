using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The reply-draft item's steps, which keep a draft in Steve's voice and off questions already answered: the four CONVENTIONS fragments, no contractions, the tracker rows and
/// the thread before a draft (none when Steve's own send is newer), no draft at all when the honest reply is none, no question
/// the thread answered, the intro asked for now, no note to Steve (the question goes to the DONE note with its default), the
/// greeting, Remote role and one-question shape, a lower level than the one he applied for answered with that role and no number of his, prose with no link, the Thanks and Steve sign-off, and check_draft.py before
/// the card names it, in that order; a LinkedIn item holds chrome and linkedin and reads
/// the live thread first, an email item opens no browser. Made-up people; the item is text, nothing is read or written.
/// </summary>
public sealed partial class ReplyDraftTests
{
    private static readonly DateTimeOffset Found = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    private static WaitingReply Waiting(string to) =>
        new("m9", "t9", to, "Sam Reed", "Re: the platform seat", Found.AddMinutes(-20), "Happy to introduce you to our VP, Dana.");

    [Fact]
    public void The_item_holds_each_new_line_in_order_before_the_draft_is_named_on_the_card()
    {
        string item = ReplyDraft.Item(Waiting("sam@acme.test"), live: true, Found);
        string[] order =
        [
            "Read the CONVENTIONS.md fragments 20261119-133302Z, 20261124-134700Z, 20261124-142100Z and 20261128-225800Z-chat1128-blog-link before drafting",
            "No contractions anywhere in the draft.",
            "Read the person's newest tracker rows and the thread (the marker's text) before drafting. When Steve's own send in the thread is newer than this message, write no draft and no TODAY.md line, and close the item as answered",
            "When the honest reply is no reply (a machine sender, nothing to answer), write NO draft file and no TODAY.md line, and close with the DONE note saying `no reply: <reason>` and holding `- none` as the only line under `## LEFT FOR STEVE`: a blast or an alert is nothing for Steve to send, and never \"read the draft and say send\".",
            "Never ask a question the thread already answered.",
            ReplyDraft.LevelStep + " Compare the role and range in the message with the role and range Steve applied for",
            "When the other person offered an intro, a referral or a named person, draft \"Could you put me in touch with ...\" now, and never hold the reply behind an application.",
            "Never a note to Steve in the draft: no `[Note to Steve: ...]`, no `[Steve: ...]`, no internal line below the greeting. A question the banks do not answer is left OUT of the reply",
            "put the question as one line under `## LEFT FOR STEVE` in your DONE note with the default you took (`default: sent without a rate line`)",
            "the line after it is the greeting his models use, `Good morning!` or `Good afternoon!` by the Central hour, and on a Monday `I hope you had a wonderful weekend.` after it",
            "the role is named once, led by Remote",
            "a reply that is not a plain decline holds exactly one question, on its own line, that asks for the next door",
            "no sentence that only says he understands.",
            "No link and no link line: write prose only.",
            "Sign every email `Thanks,` and then `Steve` on the next line, with nothing after it.",
            "Write the draft to /mnt/j/inbox-pass/reply-drafts/m9.draft.md.tmp",
            "the `OBJECTIVE:` line check_draft.py asks for, and a `NO-LINKS:` line only for the 10/29 logistics carve-out",
            "Run `python3 /mnt/j/check_draft.py /mnt/j/inbox-pass/reply-drafts/m9.draft.md` and fix every finding before the draft is named on the card",
            "Append one line to /mnt/j/TODAY.md: `- REPLY DRAFT",
            "each question the banks did not answer, one line with its default.",
        ];
        int at = 0;
        foreach (string line in order)
        {
            int found = item.IndexOf(line, StringComparison.Ordinal);
            Assert.True(found > at, $"not in order or missing: {line}");
            at = found;
        }
        Assert.Contains("\n3. Read the CONVENTIONS.md fragments", item, StringComparison.Ordinal);
        Assert.Contains("\n17. Append one line to /mnt/j/TODAY.md", item, StringComparison.Ordinal);
        Assert.Contains("a draft waits in that Gmail thread for your send", item, StringComparison.Ordinal);
        Assert.Contains("check_draft.py's last result", item, StringComparison.Ordinal);
        Assert.Contains("send nothing", item, StringComparison.Ordinal);
        Assert.DoesNotContain("bracketed note to Steve", item, StringComparison.Ordinal);
        Assert.DoesNotContain("Fix:", item, StringComparison.Ordinal);
        Assert.Equal("20261128-225800Z-chat1128-blog-link", ReplyDraft.Fragments[^1]);
        Assert.DoesNotContain((char)0x2014, item);
    }

    [Fact]
    public void A_LinkedIn_item_holds_chrome_and_linkedin_and_its_first_step_is_the_read_and_an_email_item_does_not()
    {
        string linkedIn = ReplyDraft.Item(Waiting("inmail-hit-reply@linkedin.com"), live: true, Found);
        Assert.Contains("\nHolds: chrome, linkedin\n", linkedIn, StringComparison.Ordinal);
        Assert.Contains("\n1. Read the live LinkedIn thread first, read only, in the WickedAwsome Chrome", linkedIn, StringComparison.Ordinal);
        Assert.Contains("Save the thread's text to /mnt/j/networklog/linkedin-inbox/text/t9.txt", linkedIn, StringComparison.Ordinal);
        Assert.Contains("close with the DONE note saying `thread not read`", linkedIn, StringComparison.Ordinal);

        // The 11/25 reply drafts (Sowmiya Saravanan 08:07, Ryan Alvine 11:22): with no browser the lane closed "thread not
        // read" and the reply was never drafted. A lane with no browser now writes NOT-RUN and no DONE note, and the
        // dispatcher puts the item back in ready; "thread not read" is kept for a browser that answered.
        Assert.Contains("If the browser cannot be reached (no claude-in-chrome tools, or no Linux browser listed), write the one line `not run: no browser` to /mnt/j/dispatch/running/replydraft-m9/NOT-RUN and stop: no DONE note, no draft, no TODAY.md line and no CLOSED row, so the dispatcher puts this item back in ready for a later start.", linkedIn, StringComparison.Ordinal);
        Assert.Contains("If the browser answers and the thread does not read, write no draft and no TODAY.md line", linkedIn, StringComparison.Ordinal);
        Assert.DoesNotContain("If the browser cannot be reached or the thread does not read", linkedIn, StringComparison.Ordinal);
        Assert.Contains("the thread (/mnt/j/networklog/linkedin-inbox/text/t9.txt) before drafting", linkedIn, StringComparison.Ordinal);
        Assert.Contains("\n3. Read /mnt/j/writing-samples.md", linkedIn, StringComparison.Ordinal);
        Assert.Equal("networklog/linkedin-inbox/text", ReplyDraft.ThreadTexts);

        string email = ReplyDraft.Item(Waiting("sam@acme.test"), live: true, Found);
        Assert.Contains("\nHolds:\nNeeds: jdrive\n", email, StringComparison.Ordinal);
        Assert.DoesNotContain("chrome", email, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\n2. Read /mnt/j/writing-samples.md", email, StringComparison.Ordinal);
        Assert.Contains("You open no browser and no mailbox", email, StringComparison.Ordinal);
        Assert.DoesNotContain("NOT-RUN", email, StringComparison.Ordinal);
        Assert.True(ReplyDraft.IsLinkedIn(" Notes@LinkedIn.com "));
        Assert.False(ReplyDraft.IsLinkedIn("sam@notlinkedin.com.test"));
    }

    [Fact]
    public void Every_item_answers_a_lower_level_with_the_role_he_applied_for_and_no_number_of_his_after_the_thread_and_before_an_intro()
    {
        foreach (string to in new[] { "sam@acme.test", "inmail-hit-reply@linkedin.com" })
        {
            string item = ReplyDraft.Item(Waiting(to), live: true, Found);
            int thread = item.IndexOf("Read the person's newest tracker rows and the thread", StringComparison.Ordinal);
            int level = item.IndexOf(". " + ReplyDraft.LevelStep + " ", StringComparison.Ordinal);
            int intro = item.IndexOf("When the other person offered an intro", StringComparison.Ordinal);
            Assert.True(thread > 0 && thread < level && level < intro, $"the level step is not between the thread and the intro: {to}");
            string step = item[level..intro];
            Assert.Contains("names the role he applied for, says that is the level he is targeting, and accepts neither the lower role nor a call about it", step, StringComparison.Ordinal);
            Assert.Contains("It gives no number of his own, not his ask and not his floor", step, StringComparison.Ordinal);
            Assert.Contains("its one question moves it back to the role he applied for", step, StringComparison.Ordinal);
            Assert.Contains("points to the posted range of the role he applied for, by its top", step, StringComparison.Ordinal);
            Assert.Contains("`What is the salary range for someone in Missouri?`", step, StringComparison.Ordinal);
            Assert.Contains("`LEVEL DROP: applied for <role, range>; they came back with <role, range>`", step, StringComparison.Ordinal);
            Assert.Contains("never \"no role correction\"", step, StringComparison.Ordinal);
            Assert.Contains("the `$180,000 or higher` line in standard-answers.md is never used in a reply", step, StringComparison.Ordinal);
            Assert.Contains("The same title or a higher one, with a top at or above his: this step changes nothing.", step, StringComparison.Ordinal);
        }
    }
}
