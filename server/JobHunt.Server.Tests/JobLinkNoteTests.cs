using JobHunt.Server.Infrastructure.Shared.Site;

namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87's words in the note ("I saw your &lt;Role Title&gt; posting", never "I applied"), since the human reason for
/// writing with "and wanted to put a person behind the resume." when it fits (CONVENTIONS, A HUMAN REASON FOR WRITING, and
/// its amendment: the title is the posting's own); since the one-link note the note carries one link and no posting link; and from 12/3 every note leading with the Check my work line and the
/// review link (CONVENTIONS, FIRST TOUCHES LEAD WITH "CHECK MY WORK"). The queued notes are the 06:00 invites lane's own
/// texts of 11/12 (nightly/2026-11-12/0600-invites-sonnet-5-5/texts).
/// </summary>
public sealed class JobLinkNoteTests
{
    private const string Charley = "Charley,\n\nYour team puts LLM agents into construction workflows; construction tech is my background too. TheYard, my platform, is live on Azure, .NET 10 and React.\n\ntheyard.stevenstout.biz/?r=gupojr\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Jeffrey = "Jeffrey,\n\nPricing engines like Smart CPQ have to keep shipping without going down. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=lh0pov\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Jason = "Jason,\n\nWe share Paul Sears and Kevin McGraw as mutual connections. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=p6ffha\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Emily = "Emily,\n\nKeeping insurance complexity out of therapists' way is the kind of platform work I love. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=x73in0\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Kim = "Kim,\n\nYour team ships payments on .NET. Mine too.\n\ntheyard.stevenstout.biz/?r=abc123\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string KimLonger = "Kim,\n\nYour team ships payments on .NET. I ship .NET on Azure daily.\n\ntheyard.stevenstout.biz/?r=abc123\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Reason = "and wanted to put a person behind the resume.";

    private const string Lead = "Built with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=";

    // The title sentence with the reason, then the Check my work line with the review link, then the ask; the posting
    // link is gone, so the note carries one link. Charley's hook does not fit beside the reason, and with no hook
    // "Thanks," stays (rung 5).
    [Fact]
    public void Charley_s_note_gives_the_reason_with_the_title_and_is_265()
    {
        string? note = JobLinkNote.Build(Charley, "Technical Lead Manager");

        Assert.Equal("Charley,\n\nI saw your Technical Lead Manager posting " + Reason + "\n\n" + Lead + "gupojr\n\nIs it a bad idea to connect?\n\nThanks,\nSteve\n", note);
        Assert.Equal(265, JobLinkNote.Expected(note!));
        Assert.False(JobLinkNote.SaysApplied(note!, "Technical Lead Manager"));
        Assert.Empty(TextCheck.Problems(note!, invite: true));
    }

    // With a title this long the hook does not fit beside the reason, so the note is the greeting, the title sentence with
    // the reason, the Check my work line, the ask and "Thanks," (rung 5).
    [Fact]
    public void The_invite_note_is_the_mock_s_day_0_card_word_for_word()
    {
        const string Dana = "Dana,\n\nYour platform team keeps clinical scheduling running for hospitals across the country every single day. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=t1pair\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

        string? note = JobLinkNote.Build(Dana, "Staff Software Engineer, Platform");

        Assert.Equal("Dana,\n\nI saw your Staff Software Engineer, Platform posting " + Reason + "\n\nBuilt with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=t1pair\n\nIs it a bad idea to connect?\n\nThanks,\nSteve\n", note);
        Assert.Equal(273, JobLinkNote.Expected(note!));
        Assert.Equal(42, note!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void A_short_title_keeps_the_reason_and_the_hook_after_the_check_my_work_line()
    {
        string? note = JobLinkNote.Build(Jason, "CTO");

        Assert.NotNull(note);
        Assert.Equal("Jason,\n\nI saw your CTO posting " + Reason + "\n\n" + Lead + "p6ffha\n\nWe share Paul Sears and Kevin McGraw as mutual connections.\n\nIs it a bad idea to connect?\n\nSteve\n", note);
        Assert.DoesNotContain("200+", note, StringComparison.Ordinal);
        Assert.Equal(297, JobLinkNote.Expected(note));
    }

    [Theory]
    [InlineData(Jason, "Senior Software Engineer - Lead Platform")]
    [InlineData(Jeffrey, "Senior Technical Architect")]
    [InlineData(Charley, "Technical Lead Manager")]
    public void Every_built_note_is_under_300_leads_with_check_my_work_and_carries_one_link(string queued, string role)
    {
        string? note = JobLinkNote.Build(queued, role);

        Assert.NotNull(note);
        Assert.InRange(JobLinkNote.Expected(note), 1, 299);
        string[] lines = [.. note.Split('\n').Where(line => line.Length > 0)];
        Assert.Contains(lines[1], new[] { $"I saw your {role} posting {Reason}", $"I saw your {role} posting." });
        Assert.StartsWith(Lead, lines[2], StringComparison.Ordinal);
        Assert.Contains($"\n\n{JobLinkNote.Ask}\n\n", note, StringComparison.Ordinal);
        Assert.EndsWith("Steve\n", note, StringComparison.Ordinal);
        Assert.Contains("Check my work in two minutes", note, StringComparison.Ordinal);
        Assert.Single(note.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), word => word.Contains('/', StringComparison.Ordinal));
        Assert.Null(JobLinkNote.PostingUrl(note));
        Assert.False(JobLinkNote.SaysApplied(note, role));
        Assert.Empty(TextCheck.Problems(note, invite: true));
        Assert.DoesNotContain("?r=", note.Replace("&r=", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    // The fit ladder (CONVENTIONS, A HUMAN REASON FOR WRITING, AMENDED): with a hook, "Thanks," and the proof go first, then
    // the reason gives way to the hook; with no hook, "Thanks," goes before the reason. The title sentence and the Check my
    // work line never go; a title that leaves no room even for those is null, and the row waits for the next channel.
    [Fact]
    public void A_long_title_drops_the_hook_and_never_the_title_or_the_check_line()
    {
        const string Title = "Senior Engineering Manager (Patient New Verticals)";
        string? note = JobLinkNote.Build(Emily, Title);

        Assert.NotNull(note);
        Assert.DoesNotContain("Keeping insurance", note, StringComparison.Ordinal);
        Assert.DoesNotContain("200+ zero-downtime releases", note, StringComparison.Ordinal);
        Assert.Contains($"I saw your {Title} posting {Reason}", note, StringComparison.Ordinal);
        Assert.Contains(Lead + "x73in0", note, StringComparison.Ordinal);
        Assert.Equal(291, JobLinkNote.Expected(note));

        string? bare = JobLinkNote.Build(Emily, new string('R', 90));
        Assert.NotNull(bare);
        Assert.Contains($"I saw your {new string('R', 90)} posting.\n\n", bare, StringComparison.Ordinal);
        Assert.Equal(278, JobLinkNote.Expected(bare));
        Assert.Contains(Lead + "x73in0", bare, StringComparison.Ordinal);
        Assert.Null(JobLinkNote.Build(Jeffrey, new string('R', 200)));
        Assert.True(JobLinkNote.Readable(Jeffrey));
    }

    // One case per rung of the ladder; the first rung that fits wins. R is the sentence with the reason, P the plain one.
    [Theory]
    [InlineData(1, "Kim", "CTO", true, true, true, true, 287)]
    [InlineData(2, "KimLonger", "CTO", true, true, true, false, 297)]
    [InlineData(3, "Jason", "CTO", true, true, false, false, 297)]
    [InlineData(4, "Jeffrey", "Senior Technical Architect", false, true, false, false, 290)]
    [InlineData(5, "Charley", "Technical Lead Manager", true, false, false, true, 265)]
    [InlineData(6, "Emily", "Head of Engineering, Patient Billing and Insurance Platform (US)", true, false, false, false, 297)]
    [InlineData(7, "Emily", "Senior Engineering Manager, Patient Billing, Insurance and Payments Platform (Remote, US)", false, false, false, false, 277)]
    public void Each_rung_of_the_ladder_is_built_when_the_rungs_above_it_do_not_fit(int rung, string who, string title, bool reason, bool hook, bool proof, bool thanks, int count)
    {
        string queued = who switch { "Kim" => Kim, "KimLonger" => KimLonger, "Jason" => Jason, "Jeffrey" => Jeffrey, "Charley" => Charley, _ => Emily };
        string? note = JobLinkNote.Build(queued, title);

        Assert.NotNull(note);
        Assert.True(rung is >= 1 and <= 7);
        Assert.Equal(count, JobLinkNote.Expected(note));
        Assert.Contains(reason ? $"I saw your {title} posting {Reason}\n\n{Lead}" : $"I saw your {title} posting.\n\n{Lead}", note, StringComparison.Ordinal);
        string[] words = [.. queued.Split("\n\n")[1].Split(". ", 2)];
        Assert.Equal(hook, note.Contains(words[0].TrimEnd('.'), StringComparison.Ordinal));
        Assert.Equal(proof, note.Contains(words[1].Trim().TrimEnd('.'), StringComparison.Ordinal));
        Assert.Equal(thanks, note.EndsWith("Thanks,\nSteve\n", StringComparison.Ordinal));
        Assert.False(JobLinkNote.SaysApplied(note, title));
        Assert.Empty(TextCheck.Problems(note, invite: true));
    }

    // A cold invite with no posting: the hook, the Check my work line, the proof and the ask, down the same ladder.
    [Fact]
    public void A_cold_note_is_the_hook_then_check_my_work_then_the_ask()
    {
        string? note = JobLinkNote.Cold(Jeffrey);

        Assert.Equal("Jeffrey,\n\nPricing engines like Smart CPQ have to keep shipping without going down.\n\n" + Lead + "lh0pov\n\nIs it a bad idea to connect?\n\nSteve\n", note);
        Assert.Equal(242, JobLinkNote.Expected(note!));
        Assert.Empty(TextCheck.Problems(note!, invite: true));
        Assert.Null(JobLinkNote.Cold("Kim,\n\nHello there\n\ntheyard.stevenstout.biz/?r=abc123\n\nIs it a bad idea to connect?"));
    }

    // A note a lane already wrote in the new shape reads the same: the Check my work block is set aside, the code kept.
    [Fact]
    public void A_queued_note_already_in_the_new_shape_rebuilds_to_the_same_shape()
    {
        string queued = JobLinkNote.Cold(Jeffrey)!;

        // With the proof already gone there is room for "Thanks," again; the rest is the same text.
        Assert.Equal(queued.Replace("Steve\n", "Thanks,\nSteve\n", StringComparison.Ordinal), JobLinkNote.Cold(queued));
        Assert.Equal("lh0pov", TextCheck.Code(queued));
    }

    [Theory]
    [InlineData("Amit,\n\nI applied for the Staff role.", "", true)]
    [InlineData("Amit,\n\nI saw your Staff posting. My application went in.", "", true)]
    [InlineData("Amit,\n\nI just submitted.", "", true)]
    [InlineData("Amit,\n\nI saw your Staff Engineer posting:", "Staff Engineer", false)]
    [InlineData("Amit,\n\nI saw your Applied AI Engineer posting:", "Applied AI Engineer", false)]
    public void No_note_says_he_applied_outside_the_title_s_own_words(string note, string title, bool says) => Assert.Equal(says, JobLinkNote.SaysApplied(note, title));

    [Theory]
    [InlineData("Evidence: confirmation page job-boards.greenhouse.io/conga/jobs/5285407007/confirmation, title", "job-boards.greenhouse.io/conga/jobs/5285407007")]
    [InlineData("banner at jobs.ashbyhq.com/headway/9ef73ae3-ff90-425b-96ef-0f1cb0bfc0c2/application. Resume", "jobs.ashbyhq.com/headway/9ef73ae3-ff90-425b-96ef-0f1cb0bfc0c2")]
    [InlineData("at https://jobs.lever.co/northwind/1f0e2d3c-aaaa-bbbb-cccc-1234567890ab/apply today", "jobs.lever.co/northwind/1f0e2d3c-aaaa-bbbb-cccc-1234567890ab")]
    public void The_posting_link_is_read_bare_from_the_application_row(string notes, string url) => Assert.Equal(url, JobLinkNote.PostingUrl(notes));

    // A Greenhouse embed link names its posting in its query: for= is the board, token= the job. Read as the path alone,
    // every embed application was one posting "embed/job_app", so one paired embed row marked the rest paired and the live
    // title asked the board API for a posting that does not exist.
    [Theory]
    [InlineData("APPLICATION SUBMITTED on Greenhouse: Staff Engineer. Evidence: https://job-boards.greenhouse.io/embed/job_app?for=toast&token=7432100 confirmation", "job-boards.greenhouse.io/toast/jobs/7432100")]
    [InlineData("posting https://job-boards.greenhouse.io/embed/job_app?token=7786561&for=ripple | MATCH:6 T2", "job-boards.greenhouse.io/ripple/jobs/7786561")]
    [InlineData("at boards.greenhouse.io/embed/job_app?for=aya-healthcare&token=4411223&gh_src=abc then", "boards.greenhouse.io/aya-healthcare/jobs/4411223")]
    [InlineData("at https://job-boards.greenhouse.io/embed/job_app?for=toast&amp;token=7432100", "job-boards.greenhouse.io/toast/jobs/7432100")]
    [InlineData("CONFIRMED on https://job-boards.greenhouse.io/embed/job_app/confirmation?for=billtrust&token=7826839003, page reads", "job-boards.greenhouse.io/billtrust/jobs/7826839003")]
    [InlineData("job-boards.greenhouse.io/embed/job_app/confirmation?for=toast. Posting https://job-boards.greenhouse.io/toast/jobs/8457548 read", "job-boards.greenhouse.io/toast/jobs/8457548")]
    public void An_embed_link_is_read_as_the_posting_its_query_names(string notes, string url) => Assert.Equal(url, JobLinkNote.PostingUrl(notes));

    // An embed link that names no job is no posting: the row pairs by company, as a row with no link does.
    [Theory]
    [InlineData("at https://job-boards.greenhouse.io/embed/job_app?for=toast then")]
    [InlineData("at https://job-boards.greenhouse.io/embed/job_app then")]
    [InlineData("(job-boards.greenhouse.io/embed/job_app/confirmation?for=ripple). Resume")]
    [InlineData("opening job-boards.greenhouse.io/embed/job_app?for=esri&token=<id>, no account")]
    public void An_embed_link_with_no_job_names_no_posting(string notes) => Assert.Null(JobLinkNote.PostingUrl(notes));

    [Fact]
    public void Two_embed_applications_are_two_postings_and_an_embed_link_is_its_own_board_posting()
    {
        const string Toast = "https://job-boards.greenhouse.io/embed/job_app?for=toast&token=7432100";
        Assert.False(Pairing.SamePosting(Toast, "https://job-boards.greenhouse.io/embed/job_app?for=ripple&token=7786561"));
        Assert.False(Pairing.SamePosting(Toast, "https://job-boards.greenhouse.io/embed/job_app?for=toast&token=7432101"));
        Assert.True(Pairing.SamePosting(Toast, "https://job-boards.greenhouse.io/toast/jobs/7432100"));
        Assert.True(Pairing.SamePosting("boards.greenhouse.io/embed/job_app?for=toast&token=7432100", "job-boards.greenhouse.io/toast/jobs/7432100"));
        Assert.Equal("job-boards.greenhouse.io/toast/jobs/7432100", Pairing.Bare(Toast));
    }

    [Fact]
    public async Task An_application_on_an_embed_link_asks_the_board_for_its_own_posting()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"] =
            "### 1. Kim Hot, Delta (VP). Code [code].\n\n```\nKim,\n\nYour team ships payments on .NET. I moved four apps onto one .NET platform on Azure.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n```\n";
        morning.Share.Files["inbox/tracker-inbox/20261102-120000Z-apply-delta.csv"] =
            ",Delta,Application,11/1/2026,,\"APPLICATION SUBMITTED on Greenhouse: Staff Engineer. Evidence: https://job-boards.greenhouse.io/embed/job_app?for=delta&token=4888123\"\n";
        DayReads reads = await new DayReader(morning.Share).ReadAsync(DateOnly.FromDateTime(Morning.At.UtcDateTime), default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var board = new Asked("Staff Engineer, Payments");

        Worklist list = await new JobLinks(board, new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 10, dry: true, default), default);

        Assert.Equal(["job-boards.greenhouse.io/delta/jobs/4888123"], board.Urls);
        WorkRow row = Assert.Single(list.Rows, r => r.Person == "Kim Hot");
        Assert.StartsWith("Kim,\n\nI saw your Staff Engineer, Payments posting", list.Texts[row.Row], StringComparison.Ordinal);
    }

    private sealed class Asked(string title) : IPostingCheck
    {
        public List<string> Urls { get; } = [];

        public Task<string?> LiveTitleAsync(string url, CancellationToken ct)
        {
            Urls.Add(url);
            return Task.FromResult<string?>(url.EndsWith("/jobs/4888123", StringComparison.Ordinal) ? title : null);
        }
    }

    [Fact]
    public void A_second_link_beside_the_review_link_still_fails_the_check()
    {
        string note = JobLinkNote.Build(Jeffrey, "Senior Technical Architect")!.Replace("Steve\n", "See example.com. Steve\n", StringComparison.Ordinal);

        Assert.Contains(TextCheck.Problems(note, invite: true), problem => problem.Contains("other links", StringComparison.Ordinal));
    }

    // An invite may no longer carry a posting link beside its tagged link.
    [Fact]
    public void A_posting_link_in_an_invite_now_fails_the_check()
    {
        string note = JobLinkNote.Build(Jeffrey, "Senior Technical Architect")!.Replace("\n\nIs it", "\n\njob-boards.greenhouse.io/conga/jobs/5285407007\n\nIs it", StringComparison.Ordinal);

        Assert.Contains(TextCheck.Problems(note, invite: true), problem => problem.Contains("1 other links", StringComparison.Ordinal));
    }

    [Fact]
    public void Each_board_s_answer_gives_the_posting_s_title()
    {
        Assert.Equal("Senior Technical Architect", BoardPostings.Title("job-boards.greenhouse.io", "5285407007", """{"id":5285407007,"title":"Senior Technical Architect"}"""));
        Assert.Equal("Technical Lead Manager", BoardPostings.Title("jobs.ashbyhq.com", "fb4c15fb", """{"jobs":[{"id":"aa","title":"Other"},{"id":"fb4c15fb","title":"Technical Lead Manager"}]}"""));
        Assert.Null(BoardPostings.Title("jobs.ashbyhq.com", "gone", """{"jobs":[{"id":"aa","title":"Other"}]}"""));
        Assert.Equal("Principal Engineer", BoardPostings.Title("jobs.lever.co", "x", """{"id":"x","text":"Principal Engineer"}"""));
    }

    [Fact]
    public async Task The_worklist_names_the_role_when_the_board_lists_it_and_today_s_note_when_it_does_not()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"] =
            "### 1. Kim Hot, Delta (VP). Code [code].\n\n```\nKim,\n\nYour team ships payments on .NET. I moved four apps onto one .NET platform on Azure.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n```\n";
        morning.Share.Files["inbox/tracker-inbox/20261102-120000Z-apply-delta.csv"] =
            ",Delta,Application,11/1/2026,,\"APPLICATION SUBMITTED on Greenhouse: Staff Engineer. Evidence: job-boards.greenhouse.io/delta/jobs/123/confirmation\"\n";
        DayReads reads = await new DayReader(morning.Share).ReadAsync(DateOnly.FromDateTime(Morning.At.UtcDateTime), default);

        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        Worklist live = await new JobLinks(new Postings("Staff Engineer"), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 10, dry: true, default), default);
        Worklist gone = await new JobLinks(new Postings(null), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 10, dry: true, default), default);

        WorkRow row = Assert.Single(live.Rows, r => r.Person == "Kim Hot");
        Assert.StartsWith("Kim,\n\nI saw your Staff Engineer posting " + Reason + "\n\n" + Lead + CodeOf(live.Texts[row.Row]), live.Texts[row.Row], StringComparison.Ordinal);
        Assert.DoesNotContain("job-boards.greenhouse.io", live.Texts[row.Row], StringComparison.Ordinal);
        Assert.Equal(JobLinkNote.Expected(live.Texts[row.Row]), row.Expected);
        WorkRow plain = Assert.Single(gone.Rows, r => r.Person == "Kim Hot");
        Assert.DoesNotContain("applied", gone.Texts[plain.Row], StringComparison.Ordinal);
        Assert.StartsWith("Kim,\n\nYour team ships payments on .NET.\n\n" + Lead, gone.Texts[plain.Row], StringComparison.Ordinal);
        Assert.Equal(JobLinkNote.Expected(gone.Texts[plain.Row]), plain.Expected);
    }

    // The board's title goes into the note character for character, commas, parentheses,
    // dashes and level numbers kept, and nothing added in front of it.
    [Theory]
    [InlineData("Staff Engineer, Platform")]
    [InlineData("Software Engineer III (Backend)")]
    [InlineData("Engineering Manager - Payments, L6")]
    [InlineData("Sr. Software Engineer II, Data Platform (Remote)")]
    public async Task The_board_s_title_goes_into_the_note_unchanged(string title)
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"] =
            "### 1. Kim Hot, Delta (VP). Code [code].\n\n```\nKim,\n\nYour team ships payments on .NET. I moved four apps onto one .NET platform on Azure.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n```\n";
        morning.Share.Files["inbox/tracker-inbox/20261102-120000Z-apply-delta.csv"] =
            ",Delta,Application,11/1/2026,,\"APPLICATION SUBMITTED on Greenhouse: Staff Engineer. Evidence: job-boards.greenhouse.io/delta/jobs/123/confirmation\"\n";
        DayReads reads = await new DayReader(morning.Share).ReadAsync(DateOnly.FromDateTime(Morning.At.UtcDateTime), default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);

        Worklist list = await new JobLinks(new Postings(title), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 10, dry: true, default), default);

        WorkRow row = Assert.Single(list.Rows, r => r.Person == "Kim Hot");
        Assert.StartsWith($"Kim,\n\nI saw your {title} posting", list.Texts[row.Row], StringComparison.Ordinal);
        Assert.Equal(title, row.Role);
        Assert.InRange(JobLinkNote.Expected(list.Texts[row.Row]), 1, 299);
    }

    private static string CodeOf(string note) => TextCheck.Code(note);

    private sealed class Postings(string? title) : IPostingCheck
    {
        public Task<string?> LiveTitleAsync(string url, CancellationToken ct) => Task.FromResult(title);
    }

    [Fact]
    public void The_day_0_card_is_the_mock_s_words_only_and_null_when_it_cannot_fit()
    {
        string note = Charley;
        Assert.Equal("Charley,\n\nI saw your Staff Software Engineer, Platform posting " + Reason + "\n\n" + JobLinkNote.CheckLine + " theyard.stevenstout.biz/?view=review&r=gupojr\n\nIs it a bad idea to connect?\n\nThanks,\nSteve\n",
            JobLinkNote.DayZero(note, " Staff Software Engineer, Platform "));
        Assert.Null(JobLinkNote.DayZero(note, new string('x', 200)));
        Assert.Null(JobLinkNote.DayZero("Hi there, no link here.", "Staff Engineer"));
    }

    // DayZero's ladder is rungs 5, 6 and 7: the reason with "Thanks,", the reason alone, the plain sentence. The queued
    // note's hook never goes in.
    [Theory]
    [InlineData("Technical Lead Manager", true, true)]
    [InlineData("Head of Engineering, Patient Billing and Insurance Platform (US)", true, false)]
    [InlineData("Senior Engineering Manager, Patient Billing, Insurance and Payments Platform (Remote, US)", false, false)]
    public void The_day_0_card_gives_the_reason_when_it_fits_then_drops_thanks_then_the_reason(string title, bool reason, bool thanks)
    {
        string? note = JobLinkNote.DayZero(Emily, title);

        Assert.Equal($"Emily,\n\nI saw your {title} posting{(reason ? " " + Reason : ".")}\n\n{Lead}x73in0\n\n{JobLinkNote.Ask}\n\n{(thanks ? "Thanks,\n" : string.Empty)}Steve\n", note);
        Assert.DoesNotContain("Keeping insurance", note, StringComparison.Ordinal);
        Assert.InRange(JobLinkNote.Expected(note!), 1, 299);
        Assert.Empty(TextCheck.Problems(note!, invite: true));
    }

    // 12/17 08:19 the invites lane sent Count 4647 a hook cut at "St." ("... led from St."): the split took "St. Charles" for
    // two sentences. The queued note is J:\linkedin-proof\QUEUE-hotmgr-2026-12-17.md:204 with a made-up code.
    private const string Andrew = "Andrew,\n\nGood to see Scale's public sector security led from St. Charles. I'm in the St. Louis area too.\n200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=st1217\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    [Fact]
    public void A_hook_naming_st_charles_is_sent_whole_or_not_at_all()
    {
        string? cold = JobLinkNote.Cold(Andrew);

        Assert.NotNull(cold);
        Assert.StartsWith("Andrew,\n\nGood to see Scale's public sector security led from St. Charles.\n\n" + Lead + "st1217\n\n", cold, StringComparison.Ordinal);
        Assert.DoesNotContain("from St.\n", cold, StringComparison.Ordinal);
        Assert.InRange(JobLinkNote.Expected(cold), 1, 299);
        string? built = JobLinkNote.Build(Andrew, "CTO");
        Assert.NotNull(built);
        Assert.DoesNotContain("from St.\n", built, StringComparison.Ordinal);
        Assert.True(!built.Contains("Good to see", StringComparison.Ordinal) || built.Contains("led from St. Charles.", StringComparison.Ordinal));
    }

    // A period after a common abbreviation or an initial does not end the hook: the hook is the whole first sentence.
    [Theory]
    [InlineData("Your team keeps Mt. Vernon's clinics running.", " I ship .NET on Azure daily.")]
    [InlineData("Saw that Acme Inc. Payments moved onto .NET.", " I ship .NET on Azure daily.")]
    [InlineData("Good to see Dr. Patel lead the platform team.", " I ship .NET on Azure daily.")]
    [InlineData("Your team runs payroll for U.S. Hospitals and clinics.", " I ship .NET on Azure daily.")]
    [InlineData("Good to see St. Louis on your map.", " I'm in the St. Louis area too.")]
    [InlineData("Good to see J. R. Smith lead the Ft. Worth office.", " I ship .NET on Azure daily.")]
    public void An_abbreviation_never_ends_the_hook(string hook, string proof)
    {
        string queued = $"Kim,\n\n{hook}{proof}\n\ntheyard.stevenstout.biz/?r=abc123\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

        string? cold = JobLinkNote.Cold(queued);

        Assert.Equal($"Kim,\n\n{hook}\n\n{Lead}abc123\n\n{proof.Trim()}\n\n{JobLinkNote.Ask}\n\nThanks,\nSteve\n", cold);
    }

    // A sentence that really ends still ends there, abbreviation or not before it.
    [Fact]
    public void A_real_sentence_end_still_splits_the_hook_from_the_proof()
    {
        string? cold = JobLinkNote.Cold("Kim,\n\nYour team moved to St. Louis last year. Mine is in the St. Louis area too.\n\ntheyard.stevenstout.biz/?r=abc123\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n");

        Assert.Equal($"Kim,\n\nYour team moved to St. Louis last year.\n\n{Lead}abc123\n\nMine is in the St. Louis area too.\n\n{JobLinkNote.Ask}\n\nThanks,\nSteve\n", cold);
    }
}
