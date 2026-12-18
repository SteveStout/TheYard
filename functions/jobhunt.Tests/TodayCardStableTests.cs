using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The 07:30 card pulls work off Steve (the stable plan's card rows): what needs him first, each with its control, then one
/// health line a nightly process, then the reading; the media lines that need nothing as one line; the 15-minute cap
/// enforced by moving the reading to CARD-MORE.md; an interview day's card cut to the interview, the health lines and
/// what expires; a calendar that was not read never reads as no call. The fixtures are the share's own shapes of 12/18.
/// </summary>
public sealed class TodayCardStableTests
{
    private static readonly DateTime Friday = new(2026, 12, 18, 7, 30, 0);

    private static TodayInputs Inputs() => new(Friday, null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
        string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, ["No interview or call on the calendar in the next 72 hours (Google Calendar, primary)."]);

    private const string Gpu = "NOT WORKING: GPU watchdog (gpuwatch) since Sun 12/06 00:53. Tried: graphics cards lost. Needs you: restart the box when you are at it, then type your login password once.";
    private const string Trial = "NOT WORKING: lane gpu0trial1208 (gpu0trial1208: both cards convert a title each at once) since 12/08 12:34. Tried: it stopped. Needs you: nothing; a planning session re-runs it.";
    private const string Trick = "NOT WORKING: lane trickplayall1214 (trickplayall1214: rebuild the wrong seek-preview thumbnails) since 12/14 11:06. Tried: stalled twice. Needs you: nothing; a planning session re-runs it.";
    private const string Media = "NOT WORKING: media: a failing copy plays first since 12/16 04:50. Tried: 2 failing files. Needs you: nothing; a repair lane fixes the file.";
    private const string Pounce = "NOT WORKING: pounce-24370: 1 rows read, 0 sent, first empty run since 12/17. Tried: the run of 2026-12-17. Needs you: nothing.";
    private const string Azure = "NOT WORKING: box Azure writes since 12/17 13:04. Tried: az. Needs you: sign in once on the box: az login.";

    private const string Counts = "# DARK COUNTS, written by dark_lanes.py 2026-12-18T13:10:49Z (Fri 12/18 07:10 CST)\n\n"
        + "invites: yesterday 10/14 | zero days in a row 0 | last send 2026-12-18 06:36\nmessages: yesterday 1/1 | zero days in a row 0 | last send 2026-12-18 06:38\n"
        + "apply: yesterday 4/? | zero days in a row 0 | last send 2026-12-18 06:19\ncampaign: yesterday 3/10 | zero days in a row 0 | last send 2026-12-17 08:01\n";

    private const string PassLog = "2026-12-17 08:01:06 scan: scanned 01:00 | track A: 17 | on: 211 open, 8 eligible, 8 sent of 10 left today | held: 84 no role | second pass: on: 212 open, 1 eligible, 1 sent of 2 left today | held: 88\n"
        + "2026-12-18 01:04:06 scan: 310 boards, 306 answered, 21070 postings, 59 .NET, 231 s\n2026-12-18 02:00:06 scan carry: 4 of 310 boards unread tonight, 2 answered, 23 postings\n";

    private const string Unblock = "> RULES FIRST\n\n# UNBLOCK LIST: applications that wait on you, best first (unblock_list.py, Fri 12/18 07:20 CST)\n\nUNBLOCK: 34 applications need you\n\n1. 1Password | Director | band top $369,000 | control: essay | https://x | waited 9 days\n";

    private static readonly DateOnly Today = new(2026, 12, 18), Yesterday = new(2026, 12, 17);

    private static HealthReads Health(string? counts = Counts, string policy = "{\"heal_mode\": \"shadow\"}", int shadow = 0) => new(
        [
            new(Today, "0720-triage-sonnet-5-5", "3 judged, all LEAVE. 0 archived. End 07:21."),
            new(Today, "0207-jobs-opus-5-5", "02:08 step 3: candidates 145 passed (111 feed, 20 alert, 14 page), failed 22655"),
            new(Today, "0400-reply-opus-5-5", "## Drafted\n- drafts/li-followup-zocdoc.txt (John)\n- drafts/li-followup-copilotiq.txt (David)\n- drafts/rejection-ask-worktruck.txt (Trevor)\n"),
            new(Today, "0600-feed-opus-5-5", "- Queue written and read back: linkedin-proof/QUEUE-hotmgr-2026-12-18.md, 6 blocks."),
            new(Today, "0600-invites-sonnet-5-5", "# DONE"), new(Today, "0600-messages-sonnet-5-5", "# DONE"), new(Today, "0600-apply-sonnet-5-5", "# DONE"),
            new(Today, "0600-network-sonnet-5-5", "- 2 two-way threads read from nightly/2026-12-18/0600-network-sonnet-5-5/network-threads.tsv, 2 with their text."),
            new(Today, "0000-bookkeeping-opus-5-5", "- Blockers: none. 0 refused tool calls."),
        ], PassLog, counts, Unblock, policy, shadow);

    [Fact]
    public void Each_nightly_process_prints_one_health_line_in_the_fixed_shape()
    {
        Assert.Equal(
        [
            "triage | ran 07:20 | made 3 (mails judged) | took off you: sorting job mail",
            "jobs | ran 02:07 | made 145 (roles passed the gates) | took off you: finding roles",
            "reply | ran 04:00 | made 3 (drafts) | took off you: writing replies",
            "feed | ran 06:00 | made 6 (managers queued) | took off you: finding managers",
            "invites | ran 06:00 | sent 10 of 14 | took off you: manager invites",
            "messages | ran 06:00 | sent 1 of 1 | took off you: follow-ups",
            "apply | ran 06:00 | sent 4, no target stated | took off you: applications",
            "campaign | ran 08:01 | sent 9 of 10 | took off you: manager email",
            "network | ran 06:00 | made 2 (threads read) | took off you: chasing quiet threads",
            "board scan | ran 01:04 | made 306 of 310 (boards answered) | took off you: watching 310 boards",
            "records | ran 00:00 | made its check (blockers: none) | took off you: checking the records",
            "unblock | ran 07:20 | made 34 (applications that wait on you) | took off you: one list of what waits on you",
        ], TodayHealth.Lines(Health(), Friday));
    }

    [Fact]
    public void A_lane_with_nothing_to_send_says_supply_0_and_a_lane_with_no_run_in_24_hours_did_not_run()
    {
        var reads = Health(Counts + "SUPPLY 0: messages (no accepted invite left to message)\n") with { Runs = [], PassLog = string.Empty, UnblockList = string.Empty };
        var lines = TodayHealth.Lines(reads, Friday);
        Assert.Equal("messages | DID NOT RUN | supply 0 (no accepted invite left to message) | took off you: follow-ups", lines[5]);
        Assert.Equal("triage | DID NOT RUN | none in 24 hours | took off you: sorting job mail", lines[0]);
        Assert.StartsWith("campaign | DID NOT RUN | ", lines[7], StringComparison.Ordinal);
        Assert.StartsWith("unblock | DID NOT RUN | ", lines[11], StringComparison.Ordinal);
    }

    [Fact]
    public void The_newest_run_of_each_lane_in_the_last_24_hours_is_read_and_dry_canary_and_later_runs_are_not()
    {
        var wanted = TodayHealth.Wanted(
            [(Yesterday, "0600-apply-sonnet-5-5"), (Yesterday, "0700-triage-sonnet-5-5"), (Today, "0720-triage-sonnet-5-5"), (Today, "1020-triage-sonnet-5-5"),
             (Today, "0600-apply-sonnet-5-5-dry"), (Yesterday, "canary-apply-sonnet-5-5-dry"), (Yesterday, "2000-bookkeeping-opus-5-5"), (Today, "0000-bookkeeping-opus-5-5")], Friday);
        Assert.Equal(["0000-bookkeeping-opus-5-5", "0720-triage-sonnet-5-5"], wanted.Select(w => w.Folder).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Repairs_proposed_print_while_heal_mode_is_not_on_and_never_at_0()
    {
        Assert.Equal("REPAIRS PROPOSED, NOT RUN: 3 (J:\\dispatch\\heal-shadow\\)", TodayHealth.Lines(Health(shadow: 3), Friday)[^1]);
        Assert.Equal(12, TodayHealth.Lines(Health(shadow: 0), Friday).Count);
        Assert.Equal(12, TodayHealth.Lines(Health(policy: "{\"heal_mode\": \"on\"}", shadow: 3), Friday).Count);
        Assert.Null(TodayHealth.Repairs("{\"heal_mode\": \"on\"}", 5));
        Assert.NotNull(TodayHealth.Repairs("not json", 1));
    }

    [Fact]
    public void A_media_line_that_needs_nothing_folds_to_one_line_and_a_line_that_needs_him_leads_the_card()
    {
        string card = TodayCard.Render(Inputs() with { NotWorking = [Trial, Gpu, Trick, Media, Pounce, Azure] });
        Assert.Contains("- Media: 3 open, none need you (J:\\dispatch\\NOT-WORKING.md)\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain(Trial, card, StringComparison.Ordinal);
        Assert.DoesNotContain(Media, card, StringComparison.Ordinal);
        int needs = card.IndexOf("## NOT WORKING (dispatch/NOT-WORKING.md)\n\n- " + Gpu + "\n- " + Azure + "\n", StringComparison.Ordinal);
        Assert.True(needs > 0 && needs < card.IndexOf("## CRITICAL sends", StringComparison.Ordinal));
        Assert.True(card.IndexOf("## CRITICAL sends", StringComparison.Ordinal) < card.IndexOf("- " + Pounce, StringComparison.Ordinal));
        Assert.True(TodayMedia.IsMedia(Gpu) && !TodayMedia.NeedsYou(Pounce) && !TodayMedia.IsMedia(Pounce) && !TodayMedia.IsMedia(Azure));
    }

    [Fact]
    public void What_needs_him_comes_first_then_the_health_lines_then_the_reading_and_the_counts_line_stays_first()
    {
        var inputs = Inputs() with { Health = Health(), NotWorking = [Gpu, Pounce], Funnel = "Funnel, week of Mon 12/14: 41360 postings scanned.", Status = "Written Fri 12/18 07:28:34 CST by dispatch.py.\n\n## Running\n- lane-a: opus\n" };
        string card = TodayCard.Render(inputs);
        Assert.StartsWith(TodayCard.RulesFirst + "\n\n# TODAY, Friday 12/18\n\n" + DarkCounts.Missing + "\n\n", card, StringComparison.Ordinal);
        string[] order = ["## NOT WORKING (dispatch/NOT-WORKING.md)", "## CRITICAL sends", "## Replies", "## Calls in the next 72 hours", "## Left for you", "## One decision",
            TodayHealth.Heading, "- triage | ran 07:20", TodayDraw.Informational, "Funnel, week of Mon 12/14", "## The lanes", TodayDraw.QuietReads];
        Assert.Equal(order, order.OrderBy(h => card.IndexOf(h, StringComparison.Ordinal)));
        Assert.All(order, h => Assert.True(card.IndexOf(h, StringComparison.Ordinal) > 0, h));
    }

    [Fact]
    public void A_card_past_15_minutes_moves_the_reading_to_CARD_MORE_and_ends_with_the_line_that_names_it()
    {
        string lanes = string.Concat(Enumerable.Range(1, 400).Select(i => $"- lane-{i}: opus, started 07:00 CST, a long description of the lane's work so the lanes run long\n"));
        var inputs = Inputs() with { Health = Health(), Status = "Written Fri 12/18 07:28:34 CST by dispatch.py.\n\n## Running\n" + lanes };
        var rendered = TodayCard.Split(inputs);
        Assert.NotNull(rendered.More);
        Assert.Contains("## The lanes", rendered.More, StringComparison.Ordinal);
        Assert.DoesNotContain("## The lanes", rendered.Card, StringComparison.Ordinal);
        Assert.Contains(TodayHealth.Heading, rendered.Card, StringComparison.Ordinal);
        Assert.EndsWith("More for reading, none of it needs you today: J:\\nightly\\2026-12-18\\CARD-MORE.md (about " + TodayCard.Minutes(rendered.More[rendered.More.IndexOf("## ", StringComparison.Ordinal)..]) + " minutes).\n", rendered.Card, StringComparison.Ordinal);
        Assert.True(TodayCard.Minutes(rendered.Card) <= TodayCard.CapMinutes);
        Assert.Equal("nightly/2026-12-18/CARD-MORE.md", TodayCard.MoreOf(rendered.Card));
        Assert.Null(TodayCard.Split(Inputs()).More);
    }

    [Fact]
    public void A_card_still_past_the_cap_after_every_rung_moves_its_oldest_lane_notes_and_says_so()
    {
        string note = string.Join(' ', Enumerable.Repeat("a long instruction about the disc in the drive", 60));
        string left = "## lane-quiet, closed Fri 12/18 00:00 CST\n\n## LEFT FOR STEVE\n\n- Queue it: J:\\\\dispatch\\\\proposed\\\\x.md\n\n"
            + string.Concat(Enumerable.Range(0, 12).Select(i => $"## lane-{i:00}, closed Fri 12/18 0{i % 7}:{i:00} CST\n\n## LEFT FOR STEVE\n\n- Say yes or no: {note}\n\n"));
        var rendered = TodayCard.Split(Inputs() with { Health = Health(), LeftForSteve = left });
        Assert.True(TodayCard.Minutes(rendered.Card) <= TodayCard.CapMinutes, $"{TodayCard.Minutes(rendered.Card)} minutes");
        Assert.Contains(TodayDraw.MovedLeft, rendered.More, StringComparison.Ordinal);
        // A lane with nothing left to show is neither counted nor named; the count is the notes moved, and five are named.
        int moved = rendered.More!.Split('\n').Count(l => l.StartsWith("### ", StringComparison.Ordinal));
        Assert.Contains($"- {moved} older lane notes moved past the cap to CARD-MORE.md: lane-00, lane-01, lane-02, lane-03, lane-04", rendered.Card, StringComparison.Ordinal);
        Assert.DoesNotContain("lane-quiet", rendered.Card, StringComparison.Ordinal);
        Assert.Contains("### lane-11", rendered.Card, StringComparison.Ordinal);
        Assert.StartsWith("More: the older Left for you notes, then the reading: J:\\nightly\\2026-12-18\\CARD-MORE.md", rendered.Card.Split('\n')[^2], StringComparison.Ordinal);
    }

    [Fact]
    public void The_reads_the_last_card_moved_to_CARD_MORE_are_carried_like_the_card_s_own()
    {
        string previous = "# TODAY\n\n## Rejection reads\n\n- Hooli, rejection 11/9: CRITICAL ask. Draft: nightly/x/rejection-ask-hooli.txt\n\n" + TodayHealth.Heading + "\n\n- triage | ran 07:20\n\nMore for reading: J:\\nightly\\2026-12-17\\CARD-MORE.md (about 9 minutes).\n\n"
            + "# CARD MORE\n\n" + TodayDraw.QuietReads + "\n\n- Initrode, rejection 11/2: carried. Draft: J:\\nightly\\2026-11-03\\r\\rejection-ask-initrode.txt\n";
        Assert.Equal(2, TodayReads.Carried(previous).Count);
    }

    private const string Drafted = "- REPLY DRAFT 2026-12-18 09:15: Ben Nagrani, \"Next steps\": a draft waits in that Gmail thread for your send";

    [Fact]
    public void A_reply_draft_the_drafter_appends_after_the_card_is_carried_by_the_next_card_whether_or_not_the_card_split()
    {
        string note = string.Join(' ', Enumerable.Repeat("a long instruction about the disc in the drive", 60));
        string left = string.Concat(Enumerable.Range(0, 12).Select(i => $"## lane-{i:00}, closed Fri 12/18 0{i % 7}:{i:00} CST\n\n## LEFT FOR STEVE\n\n- Say yes or no: {note}\n\n"));
        string plain = TodayCard.Split(Inputs() with { Health = Health() }).Card;
        string split = TodayCard.Split(Inputs() with { Health = Health(), LeftForSteve = left }).Card;
        string interview = TodayCard.Split(Inputs() with { Health = Health(), InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [Noon] }).Card;
        Assert.Null(TodayCard.MoreOf(plain));
        Assert.NotNull(TodayCard.MoreOf(split));
        Assert.NotNull(TodayCard.MoreOf(interview));
        // Each card closes on a different heading: the reads asking nothing, the health lines, and Expires today.
        Assert.Equal(TodayDraw.QuietReads, Last(plain));
        Assert.Equal(TodayHealth.Heading, Last(split));
        Assert.Equal(TodayDraw.ExpiresToday, Last(interview));
        foreach (string card in new[] { plain, split, interview })
        {
            Assert.Equal([Drafted], TodayDrafts.Carried(card.TrimEnd('\n') + "\n" + Drafted + "\n"));
        }
    }

    private static string Last(string card) => card.Split('\n').Last(l => l.StartsWith("## ", StringComparison.Ordinal)).Trim();

    [Fact]
    public void A_calendar_that_was_not_read_prints_calendar_unread_and_never_no_call()
    {
        string card = TodayCard.Render(Inputs() with { Calls = ["Interviews: not read (HttpRequestException)"] });
        Assert.Contains("- calendar unread this run (Interviews: not read (HttpRequestException))\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("No interview or call", card, StringComparison.Ordinal);
        Assert.Contains("- calendar unread this run\n", TodayCard.Render(Inputs() with { Calls = [] }), StringComparison.Ordinal);
    }

    private const string Noon = "Fri 12/18 12:00 PM Central, Meet w/ Ben @Meridianlink: https://teams.microsoft.com/l/meetup-join/abc (Google Calendar). Must-answers: none on file.";

    [Fact]
    public void An_interview_day_shows_the_interview_the_health_lines_and_only_what_expires_and_holds_the_rest_for_tomorrow()
    {
        string left = "## lane-x, closed Fri 12/18 06:00 CST\n\n## LEFT FOR STEVE\n\n- Answer the recruiter by 12/18 noon: the form closes today.\n- Pick a template whenever.\n";
        var inputs = Inputs() with
        {
            Health = Health(), NotWorking = [Gpu], LeftForSteve = left, UnblockList = Unblock, Calls = [Noon],
            InterviewDays = NoEmailDays.Parse("# comment\n2026-12-18\n"),
            Bookings = [new TodayBooking(Friday.AddDays(-1), new DateTime(2026, 12, 18, 12, 0, 0), ["ben.nagrani@meridianlink.com"])],
        };
        var rendered = TodayCard.Split(inputs);
        string card = rendered.Card;
        int interview = card.IndexOf("## INTERVIEW TODAY (dispatch/INTERVIEW-DAYS.txt lists Fri 12/18; Google Calendar)\n\n- " + Noon + " With: ben.nagrani@meridianlink.com.\n", StringComparison.Ordinal);
        Assert.True(interview > 0 && interview < card.IndexOf(TodayHealth.Heading, StringComparison.Ordinal));
        Assert.Contains("## Expires today\n\n- Answer the recruiter by 12/18 noon: the form closes today.\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Pick a template", card, StringComparison.Ordinal);
        Assert.DoesNotContain(Gpu, card, StringComparison.Ordinal);
        Assert.DoesNotContain("## Unblock these", card, StringComparison.Ordinal);
        Assert.Contains("Held for tomorrow's card, where it leads: NOT WORKING lines that need you; the unblock list; the calls; Left for you.", card, StringComparison.Ordinal);
        Assert.Contains(Gpu, rendered.More, StringComparison.Ordinal);

        var tomorrow = inputs with { At = Friday.AddDays(1), Calls = ["No interview or call on the calendar in the next 72 hours (Google Calendar, primary)."] };
        string next = TodayCard.Render(tomorrow);
        int held = next.IndexOf("HELD FROM YOUR INTERVIEW DAY (Fri 12/18): what needed you then waited for this card and leads it, below.", StringComparison.Ordinal);
        Assert.True(held > 0 && held < next.IndexOf(Gpu, StringComparison.Ordinal));
        Assert.Contains("Pick a template whenever.", next, StringComparison.Ordinal);
    }

    [Fact]
    public void An_interview_day_whose_calendar_was_not_read_says_so_and_never_says_no_call()
    {
        var inputs = Inputs() with { InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = ["Interviews: not read, the Function holds no Google settings"] };
        string card = TodayCard.Render(inputs);
        Assert.Contains("- calendar unread this run (Interviews: not read, the Function holds no Google settings). Open your calendar for the time and the way in.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("no call", card, StringComparison.OrdinalIgnoreCase);
    }
}
