using JobHunt.Server.Infrastructure.Shared.Site;

namespace JobHunt.Server.Tests;

/// <summary>
/// The rule "always if possible include the job link", in RULE 87's words ("I saw your
/// &lt;Role Title&gt; posting", never "I applied"), and from 12/3 every note leading with the Check my work line and the
/// review link (CONVENTIONS, FIRST TOUCHES LEAD WITH "CHECK MY WORK"). The queued notes are the 06:00 invites lane's own
/// texts of 11/12 (nightly/2026-11-12/0600-invites-sonnet-5-5/texts).
/// </summary>
public sealed class JobLinkNoteTests
{
    private const string Charley = "Charley,\n\nYour team puts LLM agents into construction workflows; construction tech is my background too. TheYard, my platform, is live on Azure, .NET 10 and React.\n\ntheyard.stevenstout.biz/?r=gupojr\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Jeffrey = "Jeffrey,\n\nPricing engines like Smart CPQ have to keep shipping without going down. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=lh0pov\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Jason = "Jason,\n\nWe share Paul Sears and Kevin McGraw as mutual connections. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=p6ffha\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Emily = "Emily,\n\nKeeping insurance complexity out of therapists' way is the kind of platform work I love. I shipped 200+ zero-downtime releases as the sole engineer on a live financial platform.\n\ntheyard.stevenstout.biz/?r=x73in0\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n";

    private const string Lead = "Built with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=";

    // 12/3 (CONVENTIONS, FIRST TOUCHES LEAD WITH "CHECK MY WORK"): the title sentence, then the Check my work line with
    // the review link, then the posting link and the ask. Charley's hook and proof do not fit beside them, so the ladder
    // drops "Thanks,", the proof and the hook, and keeps the posting link.
    [Fact]
    public void Charley_s_note_leads_with_the_title_and_check_my_work_and_is_277()
    {
        string? note = JobLinkNote.Build(Charley, "Technical Lead Manager", "jobs.ashbyhq.com/Homebound/fb4c15fb-11d3-4ab0-9497-720d08051c3f");

        Assert.Equal(
            "Charley,\n\nI saw your Technical Lead Manager posting.\n\n" + Lead + "gupojr\n\n"
            + "jobs.ashbyhq.com/Homebound/fb4c15fb-11d3-4ab0-9497-720d08051c3f\n\nIs it a bad idea to connect?\n\nSteve\n", note);
        Assert.Equal(277, JobLinkNote.Expected(note!));
        Assert.False(JobLinkNote.SaysApplied(note!, "Technical Lead Manager"));
        Assert.Empty(TextCheck.Problems(note!, invite: true));
    }

    [Fact]
    public void A_short_title_keeps_the_hook_after_the_check_my_work_line()
    {
        string? note = JobLinkNote.Build(Jason, "CTO", "jobs.lever.co/x/1f0e2d3c");

        Assert.NotNull(note);
        Assert.StartsWith("Jason,\n\nI saw your CTO posting.\n\n" + Lead + "p6ffha\n\nWe share Paul Sears and Kevin McGraw as mutual connections.", note, StringComparison.Ordinal);
        Assert.DoesNotContain("200+", note, StringComparison.Ordinal);
        Assert.InRange(JobLinkNote.Expected(note), 1, 299);
    }

    [Theory]
    [InlineData(Jason, "Senior Software Engineer - Lead Platform", "jobs.ashbyhq.com/a-place-for-mom/ee4c0ce4-ceb6-4d38-a1d5-0dda8a737d2a")]
    [InlineData(Jeffrey, "Senior Technical Architect", "job-boards.greenhouse.io/conga/jobs/5285407007")]
    [InlineData(Charley, "Technical Lead Manager", "jobs.ashbyhq.com/Homebound/fb4c15fb-11d3-4ab0-9497-720d08051c3f")]
    public void Every_built_note_is_under_300_leads_with_check_my_work_and_passes_the_outreach_checks(string queued, string role, string url)
    {
        string? note = JobLinkNote.Build(queued, role, url);

        Assert.NotNull(note);
        Assert.InRange(JobLinkNote.Expected(note), 1, 299);
        string[] lines = [.. note.Split('\n').Where(line => line.Length > 0)];
        Assert.Equal($"I saw your {role} posting.", lines[1]);
        Assert.StartsWith(Lead, lines[2], StringComparison.Ordinal);
        Assert.Contains($"\n\n{url}\n\n{JobLinkNote.Ask}", note, StringComparison.Ordinal);
        Assert.False(JobLinkNote.SaysApplied(note, role));
        Assert.Empty(TextCheck.Problems(note, invite: true));
        Assert.DoesNotContain("?r=", note.Replace("&r=", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    // The fit ladder, in the approved order: "Thanks,", the proof, the hook, then the posting link (Emily's 50-character
    // title leaves no room for it, Charley's does). The title sentence and
    // the Check my work line never go; a title that leaves no room even without the posting link is null, and the row
    // waits for the next channel.
    [Fact]
    public void A_long_title_drops_the_hook_then_the_posting_link_and_never_the_title_or_the_check_line()
    {
        const string Title = "Senior Engineering Manager (Patient New Verticals)";
        string? note = JobLinkNote.Build(Emily, Title, "jobs.ashbyhq.com/headway/9ef73ae3-ff90-425b-96ef-0f1cb0bfc0c2");

        Assert.NotNull(note);
        Assert.DoesNotContain("Keeping insurance", note, StringComparison.Ordinal);
        Assert.DoesNotContain("200+ zero-downtime releases", note, StringComparison.Ordinal);
        Assert.DoesNotContain("jobs.ashbyhq.com/headway", note, StringComparison.Ordinal);
        Assert.Contains($"I saw your {Title} posting.", note, StringComparison.Ordinal);
        Assert.Contains(Lead + "x73in0", note, StringComparison.Ordinal);
        Assert.InRange(JobLinkNote.Expected(note), 1, 299);

        string? bare = JobLinkNote.Build(Emily, new string('R', 90), "jobs.ashbyhq.com/headway/9ef73ae3-ff90-425b-96ef-0f1cb0bfc0c2");
        Assert.NotNull(bare);
        Assert.DoesNotContain("jobs.ashbyhq.com", bare, StringComparison.Ordinal);
        Assert.Contains(new string('R', 90), bare, StringComparison.Ordinal);
        Assert.Contains(Lead + "x73in0", bare, StringComparison.Ordinal);
        Assert.Null(JobLinkNote.Build(Jeffrey, new string('R', 200), "job-boards.greenhouse.io/conga/jobs/5285407007"));
        Assert.True(JobLinkNote.Readable(Jeffrey));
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

    [Fact]
    public void A_second_link_beside_the_posting_still_fails_the_check()
    {
        string note = JobLinkNote.Build(Jeffrey, "Senior Technical Architect", "job-boards.greenhouse.io/conga/jobs/5285407007")!.Replace("Steve\n", "See example.com. Steve\n", StringComparison.Ordinal);

        Assert.Contains(TextCheck.Problems(note, invite: true), problem => problem.Contains("other links", StringComparison.Ordinal));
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
    public async Task The_worklist_writes_the_link_when_the_board_lists_the_role_and_today_s_note_when_it_does_not()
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
        Assert.StartsWith("Kim,\n\nI saw your Staff Engineer posting.\n\n" + Lead + CodeOf(live.Texts[row.Row]), live.Texts[row.Row], StringComparison.Ordinal);
        Assert.Contains("\n\njob-boards.greenhouse.io/delta/jobs/123\n\n", live.Texts[row.Row], StringComparison.Ordinal);
        Assert.Equal(JobLinkNote.Expected(live.Texts[row.Row]), row.Expected);
        WorkRow plain = Assert.Single(gone.Rows, r => r.Person == "Kim Hot");
        Assert.DoesNotContain("applied", gone.Texts[plain.Row], StringComparison.Ordinal);
        Assert.StartsWith("Kim,\n\nYour team ships payments on .NET.\n\n" + Lead, gone.Texts[plain.Row], StringComparison.Ordinal);
        Assert.Equal(JobLinkNote.Expected(gone.Texts[plain.Row]), plain.Expected);
    }

    private static string CodeOf(string note) => TextCheck.Code(note);

    private sealed class Postings(string? title) : IPostingCheck
    {
        public Task<string?> LiveTitleAsync(string url, CancellationToken ct) => Task.FromResult(title);
    }
}
