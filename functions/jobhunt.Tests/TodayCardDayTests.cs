using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The 07:30 card drawn from the shapes the share held on Thu 11/12 (Fixtures/today: the 4 AM reply queue's sections A
/// and E, the Northbound gate file, the dispatcher's STATUS.md, ANSWERED.md and the LEFT-FOR-STEVE sections the card
/// read, people cut to a first name and an initial): the red flag verdict and the fit line lead every reply.
/// </summary>
public sealed class TodayCardDayTests
{
    private static readonly DateTime Thursday = new(2026, 11, 12, 7, 30, 0);

    private const string Run = "nightly/2026-11-12/0400-reply-opus-5-5";

    [Fact]
    public void The_red_flag_verdict_and_the_fit_line_lead_every_reply_drafted_or_held()
    {
        string card = TodayCard.Render(Day());

        // Held, with its draft kept: the gate file beside the kept draft gives the verdict, then the fit note, then
        // what is still unanswered in writing.
        Assert.Contains("- **Adediran S. (Northbound Talent Partners (client Beemo Automation))**, email (thread: gmail 1a1c40cd7419599a): RED FLAG: RED, 5 flags: NO NAMED DECISION-MAKER (his 11/10 \"I will confirm the specific decision-maker\" is still unconfirmed in his 5:57 PM CST 11/11 message, gmail 1a1cd0bb0f45b983)\n  FIT: PAY PASS $180,000 to $220,000 (Beemo's own careers page", card, StringComparison.Ordinal);
        Assert.Contains("  Gate: UNANSWERED IN WRITING: who makes the hiring call (asked 11/10, promised, not given)", card, StringComparison.Ordinal);
        // Held with no gate read: the verdict is the held reason's own opening clause, and the reason does not say it twice.
        Assert.Contains("- **Nitish (Quantum World Technologies)**, email (thread: gmail 1a1cbf33703305d6): RED FLAG: RED, 4 flags: F3 the same onsite Lisle role Steve declined through Brajesh 9/29 (Counts 2278 and 2279)\n  FIT: PAY NONE (no band published or passed in", card, StringComparison.Ordinal);
        Assert.Contains("  Held: recommended: no reply; a remote-only decline is kept at nightly/2026-11-12/0400-reply-opus-5-5/drafts/nitish-quantumworld.txt for his word only\n", card, StringComparison.Ordinal);
    }

    [Fact]
    public void A_red_draft_is_never_a_critical_send_and_a_reply_with_no_fit_line_says_so()
    {
        const string queue = "<!-- reply-queue: 2 -->\n## A. Inbound\n"
            + "- **Ann L.** | Acme | thread: gmail 1a | draft: nightly/2026-11-12/0400-reply-opus-5-5/drafts/gmail-acme.txt\n"
            + "- **Bo D.** | Globex | thread: linkedin 2-xyz | draft: nightly/2026-11-12/0400-reply-opus-5-5/drafts/li-globex.txt\n";
        var drafts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{Run}/drafts/gmail-acme.txt"] = "Ann, which client is this for?",
            [$"{Run}/drafts/li-globex.txt"] = "Bo, thanks.",
        };
        var gates = new Dictionary<string, string>(StringComparer.Ordinal) { [$"{Run}/drafts/gmail-acme.txt"] = "RED FLAG: RED, 5 flags: F1 a gmail.com address | PROBE: \"Who decides?\" | FIT: PAY NONE | UNANSWERED IN WRITING: client" };
        string card = TodayCard.Render(Day() with { Queue = queue, Drafts = drafts, Gates = gates });

        Assert.Contains("## CRITICAL sends\n\n- None.\n", card, StringComparison.Ordinal);
        Assert.Contains("- **Ann L. (Acme)**, email (thread: gmail 1a): RED FLAG: RED, 5 flags: F1 a gmail.com address\n  FIT: PAY NONE\n  Gate: UNANSWERED IN WRITING: client\n  RED FLAG, held for your word. The draft, sent only on your word:\n   > Ann, which client is this for?\n", card, StringComparison.Ordinal);
        Assert.Contains("- **Bo D. (Globex)**, LinkedIn (thread: linkedin 2-xyz): FIT: NOT CHECKED\n  The draft, typed live in the thread for your send once you say \"send\" or edit it:\n   > Bo, thanks.\n", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_source_hands_the_card_every_leading_verdict_line_of_a_gate_file_and_the_gate_beside_a_kept_draft()
    {
        using var scratch = new Scratch();
        scratch.Write($"{Run}/linkedin-queue.md", "<!-- reply-queue: 2 -->\n## A. Inbound\n"
            + $"- **Ann L.** | Acme | thread: linkedin 2-a | draft: {Run}/drafts/li-acme.txt\n"
            + $"- **Cy F.** | Initech | thread: gmail 3c | held: RED FLAG: RED, 5 flags: F3; recommended: no reply; draft kept at {Run}/drafts/gmail-initech.txt for his word\n");
        scratch.Write($"{Run}/drafts/li-acme.txt", "Ann, thanks.");
        scratch.Write($"{Run}/drafts/li-acme.gate.md", "> RULES FIRST\n\nUNANSWERED IN WRITING: range\nRED FLAG: YELLOW, 3 flags: F4 no range | PROBE: \"What range?\"\nFIT: PAY NONE\n\n# DRAFT: the scan below\nRED FLAG: not this one\n");
        scratch.Write($"{Run}/drafts/gmail-initech.txt", "Cy, no thanks.");
        scratch.Write($"{Run}/drafts/gmail-initech.gate.md", "RED FLAG: RED, 5 flags: F3 the thread he declined | PROBE: \"Who decides?\" | FIT: NO ROLE ON RECORD | UNANSWERED IN WRITING: who decides\n\n# DRAFT\n");
        var time = new FixedTime(new DateTimeOffset(2026, 11, 12, 13, 30, 0, TimeSpan.Zero));

        string card = TodayCard.Render(await new TodayCardSource(scratch.Store, new NoHttp(), time).ReadAsync(CancellationToken.None));

        Assert.Contains("- **Ann L. (Acme)**, LinkedIn (thread: linkedin 2-a): RED FLAG: YELLOW, 3 flags: F4 no range\n  FIT: PAY NONE\n  Gate: UNANSWERED IN WRITING: range\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("not this one", card, StringComparison.Ordinal);
        Assert.Contains("- **Cy F. (Initech)**, email (thread: gmail 3c): RED FLAG: RED, 5 flags: F3 the thread he declined\n  FIT: NO ROLE ON RECORD\n  Gate: UNANSWERED IN WRITING: who decides\n  Held: recommended: no reply; draft kept at", card, StringComparison.Ordinal);
    }

    [Fact]
    public void Replies_run_oldest_first_by_the_queue_s_since_line_each_with_its_history_line()
    {
        const string queue = "<!-- reply-queue: 2 -->\n## A. Inbound\n"
            + "- **Ann L.** | Acme | thread: linkedin 2-a | held: text not read (a LinkedIn notice carries no text)\n"
            + "Note: since: 2026-11-12 01:06\n"
            + "Note: history: his first InMail, 1:06 AM 11/12\n"
            + "- **Bo D.** | Globex | thread: gmail 1b | held: a second touch waits on his word\n"
            + "Note: since: 2026-11-09 08:00\n"
            + "Note: history: Steve's connect note 11/5, the accept 11/9, nothing since\n";
        string card = TodayCard.Render(Day() with { Queue = queue });

        Assert.Contains("- **Bo D. (Globex)**, email (thread: gmail 1b): FIT: NOT CHECKED\n  Held: a second touch waits on his word\n  History: Steve's connect note 11/5, the accept 11/9, nothing since. On the card since 11/9.\n- **Ann L. (Acme)**", card, StringComparison.Ordinal);
        Assert.Contains("  History: his first InMail, 1:06 AM 11/12. On the card since 11/12.\n", card, StringComparison.Ordinal);
    }

    [Fact]
    public void With_no_since_line_the_order_comes_from_the_last_card_and_the_queue_s_own_dates()
    {
        const string queue = "<!-- reply-queue: 2 -->\n## A. Inbound\n"
            + "- **Ann L.** | Acme | thread: linkedin 2-a | held: text not read (a LinkedIn notice carries no text)\n"
            + "- **Cy F.** | Initech | thread: linkedin 3c | held: waits on his word\n"
            + "- **Ed R.** | Hooli | thread: gmail 4e | held: waits on his word for the range\n"
            + "- **Di N.** | - | Count 3291 | held: the standing recommendation is a thank-you (11/8 queue A.3)\n";
        const string previous = "# TODAY, Wednesday 11/11\n\n## Replies (nightly/2026-11-11/0400-reply-opus-5-5/linkedin-queue.md, section A)\n\n"
            + "- **Cy F. (Initech)**, LinkedIn (thread: linkedin 3c): FIT: NOT CHECKED\n  Held: waits on his word\n  History: new in this run's queue. On the card since 11/10.\n"
            + "- **Ed R. (Hooli)**, held: waits on his word for the range\n\n## Calls in the next 72 hours\n\n- **Ann L.** is named here, not under Replies\n";
        string card = TodayCard.Render(Day() with { Queue = queue, Previous = previous });

        string[] order = ["- **Di N.** (Count 3291)", "- **Cy F. (Initech)**", "- **Ed R. (Hooli)**", "- **Ann L. (Acme)**"];
        Assert.Equal(order, order.OrderBy(o => card.IndexOf(o, StringComparison.Ordinal)));
        Assert.Contains("  History: carried from an earlier card; the queue gives no history line. On the card since 11/8.\n", card, StringComparison.Ordinal);
        Assert.Contains("waits on his word\n  History: carried from an earlier card; the queue gives no history line. On the card since 11/10.\n", card, StringComparison.Ordinal);
        Assert.Contains("for the range\n  History: carried from an earlier card; the queue gives no history line. On the card since 11/11.\n", card, StringComparison.Ordinal);
        Assert.Contains("carries no text)\n  History: new in this run's queue. On the card since 11/12.\n", card, StringComparison.Ordinal);
    }

    [Fact]
    public void Section_A_shows_only_what_needs_his_word_and_the_rest_is_one_handled_line()
    {
        const string previous = "# TODAY, Wednesday 11/11\n\n## Replies (nightly/2026-11-11/0400-reply-opus-5-5/linkedin-queue.md, section A)\n\n"
            + "- **Jessica N. (CloudForge Solutions)**, held: RED FLAG: RED, 4 flags: F3 a thread he declined; recommended: no reply\n"
            + "- **Nenad N.**, held: not found in LinkedIn Messaging on the 11/9 read-back; the standing recommendation is no reply (11/4 queue A.7)\n";
        string card = TodayCard.Render(Day() with { Previous = previous });
        string replies = card[card.IndexOf("## Replies", StringComparison.Ordinal)..card.IndexOf("## Calls", StringComparison.Ordinal)];

        // The blacklist hit (PetDesk), the sales InMail (Edward Jones) and the two carried "no reply" items with no new
        // message since the last card go to one line, oldest first; the two new RED items stay, each for his word.
        Assert.Contains("- **Adediran S. (Northbound Talent Partners (client Beemo Automation))**", replies, StringComparison.Ordinal);
        Assert.Contains("- **Nitish (Quantum World Technologies)**", replies, StringComparison.Ordinal);
        Assert.Contains("- Handled, no action: 4 (Nenad N., Jessica N., Matthew S., Jovan R.).\n", replies, StringComparison.Ordinal);
        foreach (string name in new[] { "Jovan R.", "Matthew S.", "Jessica N.", "Nenad N." })
        {
            Assert.DoesNotContain("- **" + name, replies, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_carried_reply_with_no_new_message_shows_on_two_cards_at_most()
    {
        const string queue = "<!-- reply-queue: 2 -->\n## A. Inbound\n"
            + "- **Mike S.** | Temporal Technologies | Count 3591 | held: a follow-up after the connect note waits on Steve's word; carried, no new message from him in this window\n";
        static string Previous(string since) => "# TODAY, Wednesday 11/11\n\n## Replies (x, section A)\n\n- **Mike S. (Temporal Technologies)** (Count 3591): FIT: NOT CHECKED\n  Held: waits\n  History: x. On the card since " + since + ".\n";

        string second = TodayCard.Render(Day() with { Queue = queue, Previous = Previous("11/11") });
        string third = TodayCard.Render(Day() with { Queue = queue, Previous = Previous("11/10") });

        Assert.Contains("- **Mike S. (Temporal Technologies)** (Count 3591): FIT: NOT CHECKED\n", second, StringComparison.Ordinal);
        Assert.DoesNotContain("Handled, no action", second, StringComparison.Ordinal);
        Assert.DoesNotContain("- **Mike S.", third, StringComparison.Ordinal);
        Assert.Contains("## Replies (nightly/2026-11-12/0400-reply-opus-5-5/linkedin-queue.md, section A)\n\n- Handled, no action: 1 (Mike S.).\n", third, StringComparison.Ordinal);
    }

    [Fact]
    public void A_decision_prints_once_and_one_asked_on_three_cards_with_no_answer_closes_as_its_default()
    {
        string card = TodayCard.Render(Day());
        string left = card[card.IndexOf("## Left for you", StringComparison.Ordinal)..card.IndexOf("## One decision", StringComparison.Ordinal)];

        // B was asked on four cards by the lanes this fixture names, and closed by the last one's
        // note: four cards, no answer in ANSWERED.md, so it is closed as its default, on one line. A is answered.
        Assert.Contains("- Closed as its default after 4 cards with no answer: **B. One email after an unanswered LinkedIn invite** (default: no).\n", left, StringComparison.Ordinal);
        Assert.Equal(1, Count(left.ToUpperInvariant(), "ONE EMAIL AFTER AN UNANSWERED LINKEDIN INVITE"));
        Assert.DoesNotContain("### autohunt1109-L-f1", left, StringComparison.Ordinal);
        Assert.DoesNotContain("so that line again", left, StringComparison.Ordinal);
        // The last lane's one bullet is an optional "queue it", a road the plan's 7c closed, so its lane prints nothing.
        Assert.DoesNotContain("### autohunt1109-L-f3", left, StringComparison.Ordinal);
        Assert.DoesNotContain("a 60-word check in the send", left, StringComparison.Ordinal);
        Assert.Contains("### newapp1111, closed Wed 11/11 17:11", left, StringComparison.Ordinal);
    }

    [Fact]
    public void A_decision_two_lanes_left_in_the_same_day_prints_once_under_the_first()
    {
        const string text = "## lane-a, closed Wed 11/11 20:00 CST\n\n## LEFT FOR STEVE\n- **C. The long title rule for resumes.** Your yes. Default: skip.\n\n"
            + "## lane-b, closed Thu 11/12 06:00 CST\n\n## LEFT FOR STEVE\n- **C. The long title rule for resumes.** Still open. Default: skip.\n";
        string card = TodayCard.Render(Day() with { LeftForSteve = text });

        Assert.Equal(1, Count(card, "The long title rule for resumes"));
        Assert.Contains("### lane-a, closed Wed 11/11 20:00\n\n- **C. The long title rule for resumes.** Your yes. Default: skip.\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("### lane-b", card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_proposed_list_is_one_count_that_asks_nothing_even_when_a_lane_asks_his_yes()
    {
        string card = TodayCard.Render(Day());
        int from = card.IndexOf("## The lanes", StringComparison.Ordinal);
        string lanes = card[from..card.IndexOf("\n## ", from + 3, StringComparison.Ordinal)];

        Assert.Contains("- Running: gmail403-1112: claude-opus-5-5, started 11:07 CST, attempt 1, last event 1 min ago\n- Waiting for a planning session: 21 proposals (dispatch/STATUS.md); none needs you.\n", lanes, StringComparison.Ordinal);
        Assert.DoesNotContain("Queue it", lanes, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("autohunt1109-L-f3-f1-v3-word-cap.md", lanes, StringComparison.Ordinal);
        Assert.True(WatchJudge.Reached(lanes).Pass);
    }

    [Fact]
    public void The_whole_card_passes_W14_when_a_closed_lane_left_him_a_queue_it_beside_a_send()
    {
        // The shapes of Thu 11/26 to Fri 11/27 (heal-w14-what-reached-him-20261127): three proposals a lane asked his yes
        // on, and two closed lanes whose LEFT FOR STEVE bullets say "queue it" beside one reply that is his to send.
        const string status = "Written Thu 11/12 07:25:11 CST by dispatch.py.\n\n## Running\n- none\n\n## Proposed (waits for a planning session)\n"
            + "- crosspost1119-lane.md\n- fresh-postings-seat-rule.md\n- heal-outside-reads-the-ready-commit.md\n\n## Held\n- none\n";
        const string left = "## heal-server6am-apply-20261123, closed Thu 11/12 06:10 CST\n\n## LEFT FOR STEVE\n"
            + "- Queue it: J:\\dispatch\\proposed\\heal-outside-reads-the-ready-commit.md. Also ready for a yes: J:\\dispatch\\proposed\\fresh-postings-seat-rule.md.\n\n"
            + "## replydraft-1a21320bfff31f2f, closed Thu 11/12 06:40 CST\n\n## LEFT FOR STEVE\n- read the draft and say send, or change it\n\n"
            + "## heal-w11-review-route-conversion-20261126, closed Thu 11/12 07:00 CST\n\n## LEFT FOR STEVE\n"
            + "- none (moved out 00:15 CST by bookkeeping under RULE 77)\n- queue it: J:\\dispatch\\proposed\\heal-ladder-product-readings-2026-11-26.md (code proposal; default: it stays proposed)\n";
        string card = TodayCard.Render(Day() with { Status = status, LeftForSteve = left });

        Assert.Equal("0 lines outside his two jobs", WatchJudge.Reached(card).Number);
        Assert.Contains("### replydraft-1a21320bfff31f2f, closed Thu 11/12 06:40\n\n- read the draft and say send, or change it\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("heal-ladder-product-readings", card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_whole_card_with_the_unblock_list_and_the_floors_passes_W14_and_prints_three()
    {
        // The list's count and top three lead the card in place of the JOBS rows, and a
        // ranked line that reads as a road is left out.
        const string list = "UNBLOCK: 4 applications need you\n\n1. Acme, Staff Engineer: create the account https://acme.example/1\n"
            + "2. Beta, Manager: Proposed: queue it https://beta.example/2\n3. Gamma, Lead: sign in https://gamma.example/3\n"
            + "4. Delta, Staff: the CAPTCHA https://delta.example/4\n5. Echo, Staff: sign in https://echo.example/5\n";
        string card = TodayCard.Render(Day() with { UnblockList = list, SentYesterday = "SENT YESTERDAY: invites 14/14 || TODAY BY 16:00: invites 14 | email 10" });

        Assert.Equal("0 lines outside his two jobs", WatchJudge.Reached(card).Number);
        Assert.Contains("UNBLOCK: 4 applications need you (J:\\UNBLOCK-LIST.md)\n\n- 1. Acme", card, StringComparison.Ordinal);
        Assert.Contains("- 4. Delta", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Echo", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Beta", card, StringComparison.Ordinal);
        Assert.Contains("TODAY BY 16:00: invites 14", card, StringComparison.Ordinal);
    }

    private static readonly DateTime Thursday1210 = new(2026, 12, 10, 7, 30, 0);

    private const string Run1210 = "nightly/2026-12-10/0400-reply-opus-5-5";

    // Brad's section A item as the 12/10 reply queue held it (line 91): his own reply went 12/4 8:23 AM, the ball is Brad's.
    private const string BradItem = "- **Brad Lankford** | Net Effects, Inc (client Reinsurance Group of America) | thread: linkedin 1a24146c10f6d570 | held: RED FLAG: RED, 2 flags: NO NAMED DECISION-MAKER ('the RGA hiring manager') with 1 to 2 days onsite in Chesterfield during ramp-up; answered, Steve's own LinkedIn reply 12/4 8:23 AM (Count 4327, read on the live thread 12/8 by chat1208): hybrid 1 to 2 days is not fully remote, a few days a month in Chesterfield works during ramp up, and the W2 rate, the conversion range and what moves it forward asked; no answer from Brad since; the carried draft reply-neteffects.txt (code g03tbp) was never sent and is retired; the ball is Brad's; recommended: no reply; carried, no new message since 12/9\n"
        + "Note: since: 2026-12-04 07:37\n";

    // The drafter's line for the same person, as the 12/10 07:30 card printed it under Reply drafts.
    private const string BradDraft = "- REPLY DRAFT 2026-12-04 07:38: Brad Lankford <hit-reply@linkedin.com>, \"Message replied: Senior Software Engineer position - St. Louis, Missouri (Mainly REMOTE)\": the reply text is ready for LinkedIn (J:\\inbox-pass\\reply-drafts\\1a24146c10f6d570.linkedin.txt)";

    private static TodayInputs Day1210(string queue, string previous) =>
        new(Thursday1210, $"{Run1210}/linkedin-queue.md", queue, new Dictionary<string, string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal),
            new Dictionary<string, string>(StringComparer.Ordinal), "", "", "", "", "", null, "", previous, []);

    [Fact]
    public void A_person_handled_under_Replies_is_not_listed_again_as_a_reply_draft()
    {
        string card = TodayCard.Render(Day1210("<!-- reply-queue: 2 -->\n## A. Inbound\n" + BradItem, "## Reply drafts\n\n" + BradDraft + "\n"));

        Assert.Contains("- Handled, no action: 1 (Brad Lankford).", card, StringComparison.Ordinal);
        Assert.DoesNotContain("REPLY DRAFT 2026-12-04 07:38", card, StringComparison.Ordinal);
        // The list kept beside the card still carries it: only the card stops printing it.
        Assert.Contains("REPLY DRAFT 2026-12-04 07:38: Brad Lankford", TodayDrafts.Kept(Day1210("<!-- reply-queue: 2 -->\n## A. Inbound\n" + BradItem, "## Reply drafts\n\n" + BradDraft + "\n")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_reply_draft_whose_person_is_on_no_section_A_item_still_prints()
    {
        string card = TodayCard.Render(Day1210("<!-- reply-queue: 2 -->\n## A. Inbound\n", "## Reply drafts\n\n" + BradDraft + "\n"));

        Assert.Contains(BradDraft + "\n", card, StringComparison.Ordinal);
    }

    [Fact]
    public void A_LinkedIn_draft_is_overtaken_by_a_tracker_row_that_names_the_person_with_a_later_send()
    {
        // Count 4327, trimmed: the relay address is LinkedIn's, so the row names the person, not the address.
        string[] count4327 = ["4327", "Brad Lankford", "Net Effects, Inc (client Reinsurance Group of America)", "LinkedIn InMail", "12/4/2026", "",
            "REPLY SENT by Steve himself 8:23 AM CST 12/4 in the InMail thread, answering Brad's 7:37 AM answers (Count 4275)."];
        var inputs = Day1210("<!-- reply-queue: 2 -->\n## A. Inbound\n", "## Reply drafts\n\n" + BradDraft + "\n");

        Assert.DoesNotContain("REPLY DRAFT 2026-12-04 07:38", TodayCard.Render(inputs with { Tracker = [count4327] }), StringComparison.Ordinal);
        // A send before the message it answers overtakes nothing.
        string[] earlier = [.. count4327[..6], "REPLY SENT 7:00 AM CST 12/4 in the InMail thread."];
        Assert.Contains("REPLY DRAFT 2026-12-04 07:38", TodayCard.Render(inputs with { Tracker = [earlier] }), StringComparison.Ordinal);
    }

    // Three sections of dispatch/LEFT-FOR-STEVE.md the 12/10 07:30 card printed, as the file holds them.
    private const string InvitesDark = "## heal-server6am-invites-dark-20261209, closed Wed 12/09 08:14 CST\n\n## LEFT FOR STEVE\n"
        + "- Optional: today's 6 AM invites, messages and apply never ran (the fix landed at 08:10). Say \"rerun the 6 AM lanes today\" and a lane runs them by hand within today's caps. With no word from you, they next run Thu 12/10 06:00.\n";

    private const string PoonmDraft = "## replydraft-1a25bc2693d53891, closed Wed 12/09 11:24 CST\n\n## LEFT FOR STEVE\n- read the draft and say send, or change it\n"
        + "- Shoaib (imrsoft.com) said to have sent the JD by email; not seen by this lane. default: draft says interested on title, range and type only, no JD claim.\n";

    private const string BenDraft = "## replydraft-1a25cd109dc95872, closed Wed 12/09 16:04 CST\n\n## LEFT FOR STEVE\n- read the draft and say send, or change it\n"
        + "- Ben confirmed the Team lead role and a max of $238,400 but gave no Missouri range (\"final offer will factor in Geo\"); default: the draft asks the Missouri range question and does not confirm Thursday 12:00 PM Central (the call is his).\n";

    [Fact]
    public void A_left_item_scoped_to_a_day_closes_once_that_Central_day_is_over()
    {
        var closed = new DateTime(2026, 12, 9, 8, 14, 0);
        string block = TodayParts.Left(InvitesDark, Thursday1210)[0].Blocks[0];
        Assert.Equal(new DateOnly(2026, 12, 9), TodayLeftClosers.AskedDay(block, closed));
        Assert.True(TodayLeftClosers.DatePassed(block, closed, Thursday1210));

        string card = TodayCard.Render(Day1210(string.Empty, string.Empty) with { LeftForSteve = InvitesDark });
        Assert.DoesNotContain("rerun the 6 AM lanes today", card, StringComparison.Ordinal);
        Assert.DoesNotContain("### heal-server6am-invites-dark-20261209", card, StringComparison.Ordinal);
        Assert.Contains("heal-server6am-invites-dark-20261209 (the day it asked about, Wed 12/9, is over)", card, StringComparison.Ordinal);

        // The near miss: the same words left on the card's own day still ask something today.
        string today = InvitesDark.Replace("closed Wed 12/09 08:14 CST", "closed Thu 12/10 06:28 CST", StringComparison.Ordinal);
        Assert.Contains("rerun the 6 AM lanes today", TodayCard.Render(Day1210(string.Empty, string.Empty) with { LeftForSteve = today }), StringComparison.Ordinal);
        // A block that names no day is left alone by this closer.
        Assert.Null(TodayLeftClosers.AskedDay("- read the draft and say send, or change it", closed));
    }

    [Fact]
    public void A_say_send_item_closes_when_a_send_on_the_same_role_and_company_is_on_record_after_the_lane()
    {
        const string queue = "<!-- reply-queue: 2 -->\n## A. Inbound\n- **Poonm Sarma** | Holistic Partners (client Artizent, end client BHHC) | thread: linkedin 1a25bc1e069078e1 | held: one message and not two, the reply goes by email to her colleague Shoaib Akram (the item above, drafts/reply-imrsoft.txt), which thanks her for her answers; Steve's LinkedIn questions to her had no tracker row, so one is written tonight\n";
        const string previous = "## Reply drafts\n\n- REPLY DRAFT 2026-12-09 11:03: Poonm Sarma <hit-reply@linkedin.com>, \"Message replied: Remote Job for Solution .Net Architect\": the reply text is ready for LinkedIn (J:\\inbox-pass\\reply-drafts\\1a25bc2693d53891.linkedin.txt)\n";
        // Count 4430, trimmed: his email to Shoaib on another thread, the same Solution Architect role at Artizent.
        string[] count4430 = ["4430", "Shoaib Akram", "IMR Soft (Solution Architect for Artizent; end client BHHC)", "Email", "12/10/2026", "Shoaib.a@imrsoft.com",
            "REPLY SENT 7:28 AM CST 12/10 (Gmail msg 1a260247ad6409aa, thread 1a25bc003ac9f758), on Steve's 'send to Shoaib' (07:28) after he saw the full text."];
        var inputs = Day1210(queue, previous) with { LeftForSteve = PoonmDraft };

        string card = TodayCard.Render(inputs with { Tracker = [count4430] });
        Assert.DoesNotContain("### replydraft-1a25bc2693d53891", card, StringComparison.Ordinal);
        Assert.DoesNotContain("read the draft and say send", card, StringComparison.Ordinal);
        Assert.Contains("replydraft-1a25bc2693d53891 (a send of yours since, Count 4430)", card, StringComparison.Ordinal);

        // The near misses: no later send on record, or a send on another company's role, leaves it printed.
        Assert.Contains("### replydraft-1a25bc2693d53891, closed Wed 12/9 11:24\n\n- read the draft and say send, or change it\n", TodayCard.Render(inputs), StringComparison.Ordinal);
        string[] other = ["4431", "Shyamal Singh", "Dexian (Remote .NET Lead contract; client not named)", "Email", "12/10/2026", "shyamal.singh@dexian.com", "REPLY SENT 7:44 AM CST 12/10 (Gmail msg 1a260325bdc07768)."];
        Assert.Contains("read the draft and say send", TodayCard.Render(inputs with { Tracker = [other] }), StringComparison.Ordinal);
        // The reply queue's own words for the person are the second source.
        string answered = queue.Replace("held: one message", "held: answered, Steve's email 12/10 7:28 AM (Count 4430); one message", StringComparison.Ordinal);
        Assert.DoesNotContain("read the draft and say send", TodayCard.Render(inputs with { Queue = answered }), StringComparison.Ordinal);
    }

    [Fact]
    public void A_confirm_the_call_item_closes_when_the_call_is_booked_on_the_calendar_after_the_lane()
    {
        // Count 4409, trimmed: Ben's 3:58 PM answers, the message this lane drafted for, from his own address.
        string[] count4409 = ["4409", "Ben Nagrani", "MeridianLink", "Email", "12/9/2026", "Ben.Nagrani@meridianlink.com",
            "INBOUND 3:58 PM CST 12/9 in thread 19f3e503f85d70c3 (msg 1a25cd109dc95872), answering Steve's 14:06 nudge (Count 4408)."];
        // The 12:00 PM call as events.list answers it: created 12/9 00:08 UTC, accepted by him 12/9 22:08 UTC.
        using var events = System.Text.Json.JsonDocument.Parse("""
            {"items":[{"summary":"Meet w/ Ben @Meridianlink - Sr Software Engineering - Team Lead","description":"Join: https://teams.microsoft.com/meet/2829410613628668",
              "created":"2026-12-09T00:08:11.000Z","updated":"2026-12-09T22:08:40.112Z","start":{"dateTime":"2026-12-10T12:00:00-06:00"},
              "organizer":{"email":"ben.nagrani@meridianlink.com"},"attendees":[{"email":"stevenstout11@gmail.com","self":true},{"email":"ben.nagrani@meridianlink.com","organizer":true}]}]}
            """);
        var bookings = TodayCardSource.Bookings(CalendarWeek.Calls(events.RootElement));
        Assert.Equal(new DateTime(2026, 12, 9, 16, 8, 40, 112), Assert.Single(bookings).Updated);
        var inputs = Day1210(string.Empty, string.Empty) with { LeftForSteve = BenDraft, Tracker = [count4409] };

        string card = TodayCard.Render(inputs with { Bookings = bookings });
        Assert.DoesNotContain("### replydraft-1a25cd109dc95872", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Missouri range", card, StringComparison.Ordinal);
        Assert.Contains("replydraft-1a25cd109dc95872 (the call is booked since, Thu 12/10 12:00 PM)", card, StringComparison.Ordinal);

        // The near misses: no event at that company, or one not touched since the lane closed, leaves it printed.
        Assert.Contains("Missouri range", TodayCard.Render(inputs), StringComparison.Ordinal);
        var acme = new TodayBooking(new DateTime(2026, 12, 9, 17, 0, 0), new DateTime(2026, 12, 11, 9, 0, 0), ["pat@acme.com"]);
        Assert.Contains("Missouri range", TodayCard.Render(inputs with { Bookings = [acme] }), StringComparison.Ordinal);
        var before = bookings[0] with { Updated = new DateTime(2026, 12, 9, 15, 0, 0) };
        Assert.Contains("Missouri range", TodayCard.Render(inputs with { Bookings = [before] }), StringComparison.Ordinal);
    }

    [Fact]
    public void The_fold_ladder_spends_a_rung_at_a_time_until_a_card_far_over_the_cap_fits()
    {
        // The 12/10 shape with every rung given more to spend: forty more carried names and a longer note on each lane.
        var day = Card1210();
        string many = string.Concat(Enumerable.Range(0, 40).Select(n => $"- **Person{n} Surname{n}** | Firm {n} | thread: linkedin 1a2500000000{n:0000} | held: recommended: no reply; carried, no new message since 12/9\n"));
        var inputs = day with { Queue = day.Queue.Replace("## E.", many + "## E.", StringComparison.Ordinal) };
        var minutes = Enumerable.Range(0, TodayFold.Rungs.Count + 1).Select(r => TodayCard.Minutes(TodayCard.Draw(inputs, r))).ToList();

        Assert.True(minutes[0] > TodayCard.CapMinutes, $"the unfolded card reads {minutes[0]} minutes");
        for (int r = 1; r < minutes.Count; r++)
        {
            Assert.True(minutes[r] <= minutes[r - 1], $"rung {r} ({TodayFold.Rungs[r - 1]}) raised the card from {minutes[r - 1]} to {minutes[r]} minutes");
        }
        Assert.True(minutes[^1] < minutes[0]);
        string card = TodayCard.Render(inputs);
        Assert.True(TodayCard.Minutes(card) <= TodayCard.CapMinutes, $"the card reads {TodayCard.Minutes(card)} minutes");
        Assert.DoesNotContain($"over the {TodayCard.CapMinutes}-minute cap", card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_12_10_card_fits_the_cap_with_nothing_he_acts_on_folded_away()
    {
        var rendered = TodayCard.Split(Card1210());
        string card = rendered.Card;

        Assert.True(TodayCard.Minutes(card) <= TodayCard.CapMinutes, $"the card reads {TodayCard.Minutes(card)} minutes");
        Assert.DoesNotContain($"over the {TodayCard.CapMinutes}-minute cap", card, StringComparison.Ordinal);
        // Every CRITICAL send in full, every unblock row, every NOT WORKING line, still there.
        foreach (string send in new[] { "To: x@imrsoft.com", "Subject: Re: Job Description || . Net Lead || Remote", "What hourly rate has the client approved for this role, and is it W2 or C2C?" })
        {
            Assert.Contains(send, card, StringComparison.Ordinal);
        }
        Assert.Equal(3, Count(card, "CRITICAL, an email under your name to"));
        Assert.Contains("- MaintainX, Senior Principal Software Developer, Mobile Platform, band top $300,000:", card, StringComparison.Ordinal);
        Assert.Contains("- MaintainX, Principal Applied AI Engineer, band top $271,000:", card, StringComparison.Ordinal);
        // The NOT WORKING lines that need nothing are reading, moved to CARD-MORE.md with the rest of it; the two GPU lanes are one media line.
        Assert.Equal(2, (card + rendered.More).Split('\n').Count(l => l.StartsWith("- NOT WORKING: ", StringComparison.Ordinal)));
        Assert.Contains("- " + TodayMedia.Line(2) + "\n", rendered.More, StringComparison.Ordinal);
        // What folded: the draft's sources and the repeats of a CRITICAL send; the lane notes and the handled names fit once the reading moved.
        Assert.DoesNotContain("> OBJECTIVE:", card, StringComparison.Ordinal);
        // With the reading moved to CARD-MORE.md the card fits before the handled names' rung, so they stay named.
        Assert.Contains("- Handled, no action: 78", card, StringComparison.Ordinal);
        Assert.DoesNotContain("the handled names", card, StringComparison.Ordinal);
        Assert.Contains("### heal-w6-the-06-00-run-20261209", card, StringComparison.Ordinal);
    }

    [Fact]
    public void A_thin_day_keeps_its_draft_sources_and_its_full_replies()
    {
        var day = Card1210();
        var lines = day.Queue.Split('\n');
        int second = Array.FindIndex(lines, Array.FindIndex(lines, l => l.StartsWith("- **", StringComparison.Ordinal)) + 1, l => l.StartsWith("- **", StringComparison.Ordinal));
        string thin = string.Join("\n", lines.Take(second));
        var inputs = day with { Queue = thin, Previous = string.Empty, LeftForSteve = string.Empty };

        string card = TodayCard.Render(inputs);
        Assert.Equal(TodayCard.Draw(inputs, 0), card);
        Assert.Contains("   > OBJECTIVE: answer the Solution Architect role", card, StringComparison.Ordinal);
        Assert.Contains("  Gate: UNANSWERED IN WRITING: what sets the offer inside the range", card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_CRITICAL_sends_are_never_folded_away_on_any_rung()
    {
        var inputs = Card1210();
        string whole = TodayCard.Draw(inputs, 0);
        string Critical(string card) => card[card.IndexOf("## CRITICAL sends", StringComparison.Ordinal)..card.IndexOf("\n## Replies", StringComparison.Ordinal)];

        for (int r = 1; r <= TodayFold.Rungs.Count; r++)
        {
            string card = TodayCard.Draw(inputs, r);
            foreach (string line in Critical(whole).Split('\n').Where(l => l.StartsWith("   > ", StringComparison.Ordinal) && !l.StartsWith("   > OBJECTIVE", StringComparison.Ordinal)
                && !l.StartsWith("   > FILES READ", StringComparison.Ordinal) && !l.StartsWith("   > THREAD-STATE", StringComparison.Ordinal) && !l.StartsWith("   > NO-RESUME", StringComparison.Ordinal)))
            {
                Assert.Contains(line, Critical(card), StringComparison.Ordinal);
            }
            Assert.Equal(3, Count(Critical(card), "CRITICAL, an email under your name to"));
            Assert.Equal(3, Count(Critical(card), "Say \"send\", or edit it."));
        }
    }

    /// <summary>
    /// The inputs of the Thu 12/10 07:30 card (Gmail 1a26025a9a6c9c62, 4,423 words): the 4 AM queue's sections A and E,
    /// the four drafts and their gate lines as they stood at 07:30, the LEFT-FOR-STEVE sections that closed in the 24 hours
    /// before it, the card's own head lines, and that card read back as the one before it, people cut to a first name
    /// and an initial and addresses to their domain.
    /// </summary>
    private static TodayInputs Card1210()
    {
        var parts = new Dictionary<string, string>(StringComparer.Ordinal);
        string? key = null;
        foreach (string line in Fixture("inputs-2026-12-10.md").Split('\n'))
        {
            if (line.StartsWith("=== ", StringComparison.Ordinal))
            {
                key = line[4..];
                parts[key] = string.Empty;
            }
            else if (key is not null)
            {
                parts[key] += (parts[key].Length > 0 ? "\n" : string.Empty) + line;
            }
        }
        string[] names = ["reply-imrsoft", "reply-dexian-lead", "reply-dexian-dev", "reply-mansfield"];
        return new TodayInputs(Thursday1210, $"{Run1210}/linkedin-queue.md", Fixture("linkedin-queue-2026-12-10.md"),
            names.ToDictionary(n => $"{Run1210}/drafts/{n}.txt", n => parts["draft " + n], StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal),
            names.ToDictionary(n => $"{Run1210}/drafts/{n}.txt", n => parts["gate " + n], StringComparer.Ordinal),
            parts["status"], Fixture("left-for-steve-2026-12-10.md"), string.Empty, string.Empty, string.Empty, null, string.Empty,
            Fixture("previous-2026-12-10.md"), [parts["calls"].Trim()], parts["funnel"].Trim())
        {
            SentYesterday = parts["sent"].Trim(),
            Signal = parts["signal"].Trim(),
            NotWorking = [.. parts["notworking"].Split('\n').Where(l => l.Length > 0)],
            LinkedIn = new LinkedInPosting("not_set_up", null, "https://theyard.stevenstout.biz/linkedin"),
            Unblock = [.. parts["unblock"].Split('\n').Where(l => l.Length > 0).Select(Unblocked)],
            // What Part C closes on, as the tracker and the calendar held it by 09:00: Ben's 3:58 PM answers (Count 4409),
            // the email to Shoaib on the Artizent role (Count 4430), and the 12:00 PM call he accepted at 4:08 PM.
            Tracker =
            [
                ["4409", "Ben N.", "MeridianLink", "Email", "12/9/2026", "x@meridianlink.com", "INBOUND 3:58 PM CST 12/9 in thread 19f3e503f85d70c3 (msg 1a25cd109dc95872)."],
                ["4430", "Shoaib A.", "IMR Soft (Solution Architect for Artizent; end client BHHC)", "Email", "12/10/2026", "x@imrsoft.com", "REPLY SENT 7:28 AM CST 12/10 (Gmail msg 1a260247ad6409aa, thread 1a25bc003ac9f758)."],
            ],
            Bookings = [new TodayBooking(new DateTime(2026, 12, 9, 16, 8, 40), new DateTime(2026, 12, 10, 12, 0, 0), ["x@meridianlink.com"])],
        };
    }

    // "MaintainX, <role>, band top $300,000: <control> <link>" read back into its row.
    private static UnblockRow Unblocked(string line)
    {
        int band = line.IndexOf(", band top $", StringComparison.Ordinal), colon = line.IndexOf(": ", band, StringComparison.Ordinal), link = line.LastIndexOf(' ');
        int comma = line.IndexOf(", ", StringComparison.Ordinal);
        return new UnblockRow(line[..comma], line[(comma + 2)..band], int.Parse(line[(band + 12)..colon].Replace(",", string.Empty, StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture),
            line[(link + 1)..], line[(colon + 2)..link]);
    }

    private static TodayInputs Day() => new(
        Thursday,
        $"{Run}/linkedin-queue.md",
        Fixture("linkedin-queue-2026-11-12.md"),
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{Run}/drafts/adediran-beemo.txt"] = "Sunday,\n\nWho makes the final hiring decision on this role?\n\nSteve",
        },
        new HashSet<string>(StringComparer.Ordinal),
        new Dictionary<string, string>(StringComparer.Ordinal) { [$"{Run}/drafts/adediran-beemo.txt"] = Leading(Fixture("adediran-beemo.gate.md")) },
        Fixture("status-2026-11-12.md"),
        Fixture("left-for-steve-2026-11-12.md"),
        Fixture("answered-2026-11-12.md"),
        string.Empty,
        string.Empty,
        null,
        string.Empty,
        string.Empty,
        []);

    private static int Count(string text, string part) => (text.Length - text.Replace(part, string.Empty, StringComparison.Ordinal).Length) / part.Length;

    /// <summary>A gate file's lines before its first heading, as the source hands them over.</summary>
    private static string Leading(string gate) => string.Join("\n", TodayParts.Lines(gate).TakeWhile(l => !l.StartsWith('#')).Where(l => l.Trim().Length > 0 && !l.StartsWith('>')));

    private static string Fixture(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "functions", "jobhunt.Tests", "Fixtures", "today", name);
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }
        throw new InvalidOperationException("Fixtures/today/" + name + " not found above " + AppContext.BaseDirectory);
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no network in this test");
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
