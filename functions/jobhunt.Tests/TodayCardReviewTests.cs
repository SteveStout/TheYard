using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The card's edges CodeRabbit read on the request of the 07:30 card's reorder: what an interview day keeps and what the
/// morning after it shows, a decision closed as its default wherever its lane is drawn, a campaign pass in shadow, a
/// count file past its age in the health lines, the overflow pointer, a call time inside a longer one, a malformed list
/// time, and the overflow a failed card write leaves behind.
/// </summary>
public sealed class TodayCardReviewTests
{
    private static readonly DateTime Friday = new(2026, 12, 18, 7, 30, 0);

    private static TodayInputs Inputs(DateTime? at = null) => new(at ?? Friday, null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
        string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, ["No interview or call on the calendar in the next 72 hours (Google Calendar, primary)."]);

    private const string Noon = "Fri 12/18 12:00 PM Central, Meet w/ Ben @Meridianlink: https://teams.microsoft.com/l/meetup-join/abc (Google Calendar). Must-answers: none on file.";

    private static string Note => string.Join(' ', Enumerable.Repeat("a long instruction about the disc in the drive", 60));

    [Fact]
    public void An_interview_day_keeps_what_expires_today_from_every_section_that_needs_him()
    {
        var inputs = Inputs() with
        {
            InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [Noon],
            Decision = "- Pick the start date by today: HR closes the form tonight.\n",
            Walls = "- Acme's recruiter replied: send the signed form by 12/18.\n- Initech's portal wants a password whenever.\n",
        };
        string card = TodayCard.Split(inputs).Card;
        string expires = card[card.IndexOf(TodayDraw.ExpiresToday, StringComparison.Ordinal)..];
        Assert.Contains("- Pick the start date by today: HR closes the form tonight.\n", expires, StringComparison.Ordinal);
        Assert.Contains("- Acme's recruiter replied: send the signed form by 12/18.\n", expires, StringComparison.Ordinal);
        Assert.DoesNotContain("Initech", card, StringComparison.Ordinal);
        Assert.DoesNotContain("## One decision", card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_monday_after_an_interview_shows_the_whole_wall_list_the_next_morning()
    {
        var monday = new DateTime(2026, 12, 21, 7, 30, 0);
        var inputs = Inputs(monday.AddDays(1)) with { InterviewDays = NoEmailDays.Parse("2026-12-21\n"), Walls = "- Initech's portal wants a password reset.\n" };
        Assert.Contains("- Initech's portal wants a password reset.\n", TodayCard.Render(inputs), StringComparison.Ordinal);
        Assert.DoesNotContain("Initech", TodayCard.Render(inputs with { InterviewDays = NoEmailDays.None }), StringComparison.Ordinal);
    }

    // Three lanes ask the same lettered decision with a default, so it closes as that default; the lanes run long, so the
    // oldest move to CARD-MORE.md past the cap.
    private static string Closing(string ask, string title = "One email after the call to the recruiter") => string.Concat(Enumerable.Range(0, 12).Select(i => $"## lane-{i:00}, closed Fri 12/18 0{i % 7}:{i:00} CST\n\n## LEFT FOR STEVE\n\n"
        + (i < 3 ? $"- **B. {title}**: {ask}. Default: no.\n" : string.Empty) + $"- Say yes or no: {Note}\n\n"));

    [Fact]
    public void A_decision_closed_as_its_default_is_closed_in_the_lane_notes_moved_past_the_cap_too()
    {
        var rendered = TodayCard.Split(Inputs() with { LeftForSteve = Closing("say yes or no about the recruiter email") });
        Assert.Contains(TodayDraw.MovedLeft, rendered.More, StringComparison.Ordinal);
        Assert.Contains("### lane-00", rendered.More, StringComparison.Ordinal);
        Assert.DoesNotContain("say yes or no about the recruiter email", rendered.More, StringComparison.Ordinal);
        Assert.DoesNotContain("say yes or no about the recruiter email", rendered.Card, StringComparison.Ordinal);
        Assert.Contains("- Closed as its default after 3 cards with no answer: **B. One email after the call to the recruiter** (default: no).", rendered.Card, StringComparison.Ordinal);
    }

    [Fact]
    public void A_decision_closed_as_its_default_never_reads_as_expiring_on_an_interview_day()
    {
        var inputs = Inputs() with { InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [Noon], LeftForSteve = Closing("decide by today") };
        Assert.DoesNotContain("decide by today", TodayCard.Split(inputs).Card, StringComparison.Ordinal);
        // The line that says it closed needs nothing, though its title names the day.
        string card = TodayCard.Split(inputs with { LeftForSteve = Closing("say yes or no", "One email to the recruiter by 12/18") }).Card;
        Assert.DoesNotContain("by 12/18", card[card.IndexOf(TodayDraw.ExpiresToday, StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public void The_interview_is_printed_once_and_a_draft_s_own_words_never_make_its_send_expire()
    {
        string call = "Fri 12/18 12:00 PM Central, Meet w/ Ben @Meridianlink (Google Calendar). Must-answers: the rate, before the call today.";
        string card = TodayCard.Split(Inputs() with { InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [call] }).Card;
        Assert.Single(card.Split('\n'), l => l.Contains("Must-answers: the rate", StringComparison.Ordinal));
        string send = "1. CRITICAL, an email under your name to Ann, a reply on Count 1. Full text:\n   > I can talk by today.\n   Draft: drafts/a.txt. Say \"send\", or edit it.";
        Assert.Empty(TodayInterview.Expiring(Inputs(), [send]));
        Assert.Single(TodayInterview.Expiring(Inputs(), [send.Replace("Full text:", "Send it by today. Full text:", StringComparison.Ordinal)]));
    }

    [Fact]
    public void A_decision_whose_block_names_another_is_still_shown_when_the_cap_moves_its_lane()
    {
        string left = "## lane-old, closed Fri 12/18 00:00 CST\n\n## LEFT FOR STEVE\n\n- **B. Choose the interview slot for Acme**: pick one; it also settles Choose the recruiter email for Acme.\n"
            + $"- Say yes or no: {Note}\n\n"
            + string.Concat(Enumerable.Range(1, 11).Select(i => $"## lane-{i:00}, closed Fri 12/18 0{i % 7}:{i:00} CST\n\n## LEFT FOR STEVE\n\n"
                + (i == 11 ? "- **A. Choose the recruiter email for Acme**: yes or no.\n" : string.Empty) + $"- Say yes or no: {Note}\n\n"));
        var rendered = TodayCard.Split(Inputs() with { LeftForSteve = left });
        Assert.Contains("### lane-old", rendered.More, StringComparison.Ordinal);
        Assert.Contains("**B. Choose the interview slot for Acme**", rendered.More, StringComparison.Ordinal);
        Assert.Contains("**A. Choose the recruiter email for Acme**", rendered.Card, StringComparison.Ordinal);
    }

    [Fact]
    public void An_expiring_email_is_listed_once_though_the_card_draws_it_as_a_send_and_as_a_reply()
    {
        const string draft = "nightly/2026-12-18/0400-reply-opus-5-5/drafts/gmail-acme.txt";
        var inputs = Inputs() with
        {
            InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [Noon],
            Queue = $"<!-- reply-queue: 2 -->\n# Reply queue\n\n## A. Inbound\n- **Ann Lee** | Acme | thread: gmail 1a2b | draft: {draft}\n",
            Drafts = new Dictionary<string, string> { [draft] = "Ann,\nTuesday works." },
            Gates = new Dictionary<string, string> { [draft] = "> RULES FIRST\n\nUNANSWERED IN WRITING: confirm the rate by today\n" },
        };
        string card = TodayCard.Split(inputs).Card;
        string expires = card[card.IndexOf(TodayDraw.ExpiresToday, StringComparison.Ordinal)..];
        Assert.Single(expires.Split('\n'), l => l.Contains("confirm the rate by today", StringComparison.Ordinal));
    }

    [Fact]
    public void A_time_in_a_call_s_must_answers_never_brings_another_booking_s_people()
    {
        string call = "Fri 12/18 12:00 PM Central, Meet w/ Ann @Acme (Google Calendar). Must-answers: confirm the 2:30 PM handoff.";
        var inputs = Inputs() with
        {
            InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [call],
            Bookings = [new TodayBooking(Friday, new DateTime(2026, 12, 18, 12, 0, 0), ["ann@acme.com"]), new TodayBooking(Friday, new DateTime(2026, 12, 18, 14, 30, 0), ["bob@initech.com"])],
        };
        Assert.Contains($"- {call} With: ann@acme.com.\n", TodayInterview.Section(inputs), StringComparison.Ordinal);
    }

    private static HealthReads Reads(string passLog = "", string? counts = null, string unblock = "") => new([], passLog, counts, unblock, "{}", 0);

    [Fact]
    public void A_campaign_pass_in_shadow_says_what_it_wrote_and_never_that_it_sent()
    {
        const string shadow = "2026-12-18 08:01:06 scan: scanned 01:00 | on: 211 open, 8 eligible, 8 written of 10 left today | held: 84 no role\n";
        const string both = "2026-12-18 08:01:06 scan: on: 211 open, 8 eligible, 3 sent of 10 left today | second pass: on: 212 open, 2 eligible, 2 written of 7 left today\n";
        var at = Friday.AddHours(2);
        Assert.Equal("campaign | ran 08:01 | sent 0 of 10, 8 written as proposals (shadow) | took off you: manager email", TodayHealth.Lines(Reads(shadow), at)[7]);
        Assert.Equal("campaign | ran 08:01 | sent 3 of 10, 2 written as proposals (shadow) | took off you: manager email", TodayHealth.Lines(Reads(both), at)[7]);
    }

    private const string Sends = "invites: yesterday 10/14 | zero days in a row 0\nmessages: yesterday 1/1 | zero days in a row 0\nSUPPLY 0: apply (no role passed the gates)\n";

    [Theory]
    [InlineData("2026-12-17T07:00:00Z")]
    [InlineData(null)]
    public void A_count_file_past_its_age_or_with_no_written_time_reads_as_unread_in_the_health_lines(string? written)
    {
        string counts = (written is null ? "# DARK COUNTS\n\n" : $"# DARK COUNTS, written by dark_lanes.py {written} (x)\n\n") + Sends;
        var lines = TodayHealth.Lines(Reads(counts: counts), Friday);
        Assert.Equal("invites | DID NOT RUN | sent count not read (dispatch/DARK-COUNTS.md) | took off you: manager invites", lines[4]);
        Assert.Equal("apply | DID NOT RUN | sent count not read (dispatch/DARK-COUNTS.md) | took off you: applications", lines[6]);
        var fresh = TodayHealth.Lines(Reads(counts: "# DARK COUNTS, written by dark_lanes.py 2026-12-18T07:00:00Z (x)\n\n" + Sends), Friday);
        Assert.Equal("invites | DID NOT RUN | sent 10 of 14 | took off you: manager invites", fresh[4]);
        Assert.Equal("apply | DID NOT RUN | supply 0 (no role passed the gates) | took off you: applications", fresh[6]);
    }

    [Fact]
    public void A_list_time_no_calendar_holds_never_stops_the_card()
    {
        string list = "# UNBLOCK LIST (unblock_list.py, Fri 13/18 07:20 CST)\n\nUNBLOCK: 3 applications need you\n";
        Assert.Equal("unblock | DID NOT RUN | list time not read (J:\\UNBLOCK-LIST.md) | took off you: one list of what waits on you", TodayHealth.Lines(Reads(unblock: list), Friday)[11]);
    }

    [Fact]
    public void The_overflow_a_card_names_is_its_own_closing_pointer_not_a_path_its_notes_mention()
    {
        string card = "# TODAY\n\n- Read J:\\nightly\\2026-12-17\\CARD-MORE.md before sending.\n\nMore for reading, none of it needs you today: J:\\nightly\\2026-12-18\\CARD-MORE.md (about 4 minutes).\n"
            + "- REPLY DRAFT 2026-12-18 09:15: Ben, \"Next steps\": a draft waits\n";
        Assert.Equal("nightly/2026-12-18/CARD-MORE.md", TodayCard.MoreOf(card));
        Assert.Null(TodayCard.MoreOf("- Read J:\\nightly\\2026-12-17\\CARD-MORE.md before sending.\n"));
    }

    [Fact]
    public void A_call_at_12_30_is_not_given_the_people_of_a_call_at_2_30()
    {
        string early = "Fri 12/18 12:30 PM Central, Meet w/ Ann @Acme (Google Calendar).", late = "Fri 12/18 2:30 PM Central, Meet w/ Bob @Initech (Google Calendar).";
        var inputs = Inputs() with
        {
            InterviewDays = NoEmailDays.Parse("2026-12-18\n"), Calls = [early, late],
            Bookings = [new TodayBooking(Friday, new DateTime(2026, 12, 18, 12, 30, 0), ["ann@acme.com"]), new TodayBooking(Friday, new DateTime(2026, 12, 18, 14, 30, 0), ["bob@initech.com"])],
        };
        string section = TodayInterview.Section(inputs);
        Assert.Contains($"- {early} With: ann@acme.com.\n", section, StringComparison.Ordinal);
        Assert.Contains($"- {late} With: bob@initech.com.\n", section, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_card_write_that_fails_leaves_the_overflow_the_current_card_names()
    {
        string lanes = string.Concat(Enumerable.Range(1, 400).Select(i => $"- lane-{i}: opus, started 07:00 CST, a long description of the lane's work so the lanes run long\n"));
        var share = new MemoryShare().Put("TODAY.md", "the 07:30 card").Put("nightly/2026-12-18/CARD-MORE.md", "the 07:30 card's reading")
            .Put("dispatch/STATUS.md", "Written Fri 12/18 07:28:34 CST by dispatch.py.\n\n## Running\n" + lanes);
        var store = new CardWriteFails(share);
        var time = new FixedTime(new DateTimeOffset(2026, 12, 18, 16, 0, 0, TimeSpan.Zero));
        await Assert.ThrowsAsync<IOException>(() => TodayCardTimer.WriteAsync(store, new TodayCardSource(store, new NoHttp(), time), null, time, "hand run", CancellationToken.None));
        Assert.Equal("the 07:30 card", share.Text("TODAY.md"));
        Assert.Equal("the 07:30 card's reading", share.Text("nightly/2026-12-18/CARD-MORE.md"));
    }

    [Fact]
    public async Task The_card_stages_under_its_own_name_never_the_one_the_funnel_splice_uses()
    {
        string lanes = string.Concat(Enumerable.Range(1, 400).Select(i => $"- lane-{i}: opus, started 07:00 CST, a long description of the lane's work so the lanes run long\n"));
        var share = new MemoryShare().Put("dispatch/STATUS.md", "Written Fri 12/18 07:28:34 CST by dispatch.py.\n\n## Running\n" + lanes);
        var time = new FixedTime(new DateTimeOffset(2026, 12, 18, 16, 0, 0, TimeSpan.Zero));
        await TodayCardTimer.WriteAsync(share, new TodayCardSource(share, new NoHttp(), time), null, time, "hand run", CancellationToken.None);
        Assert.DoesNotContain(MergePaths.Temp(TodayCard.Path), share.Touched);
        Assert.Contains(TodayCardTimer.Staged, share.Touched);
        Assert.True(share.Files.ContainsKey(TodayCard.Path) && share.Files.ContainsKey("nightly/2026-12-18/CARD-MORE.md"));
    }

    /// <summary>The share refusing the card's own write, as one that stops part way through a hand run.</summary>
    private sealed class CardWriteFails(IMergeStore inner) : IMergeStore
    {
        public Task<bool> ExistsAsync(string path, CancellationToken ct) => inner.ExistsAsync(path, ct);

        public Task<byte[]> ReadAsync(string path, CancellationToken ct) => inner.ReadAsync(path, ct);

        public Task<MergeEntry?> StatAsync(string path, CancellationToken ct) => inner.StatAsync(path, ct);

        public Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct) => inner.ListFilesAsync(folder, ct);

        public Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct) => inner.ListFoldersAsync(folder, ct);

        public Task EnsureFolderAsync(string folder, CancellationToken ct) => inner.EnsureFolderAsync(folder, ct);

        public Task MoveAsync(string path, string destination, CancellationToken ct) => inner.MoveAsync(path, destination, ct);

        public Task AppendAsync(string path, byte[] bytes, CancellationToken ct) => inner.AppendAsync(path, bytes, ct);

        public Task WriteAsync(string path, byte[] bytes, CancellationToken ct) =>
            path == TodayCardTimer.Staged ? throw new IOException("the share did not answer") : inner.WriteAsync(path, bytes, ct);

        public Task ReplaceAsync(string tempPath, string path, CancellationToken ct) => inner.ReplaceAsync(tempPath, path, ct);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no network in a test");
    }
}
