
using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// Saving, the dry run and publish (ADR: LinkedIn posting through the self-serve API), against memory stores with LinkedIn
/// played by a script: every refusal, the hash, each step recorded before the next so a crash between any two carries
/// on and never posts twice, a call nobody saw settled by hand, the comment's two routes and the browser floor, and the
/// blog post's address written without touching its pictures.
/// </summary>
public sealed class LinkedInPublishTests
{
    [Fact]
    public async Task Saving_keeps_the_parts_reads_the_pdf_s_pages_and_refuses_what_is_wrong()
    {
        var kit = new LinkedInKit();
        int id = await kit.PostAsync();
        var save = new SaveLinkedInPostHandler(kit.Store, kit.Blog, kit.Tools);
        Assert.Equal("kept", (await save.HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, "Feed", "Comment", "Title", false), CancellationToken.None)).Outcome);
        Assert.Equal("wrong", (await save.HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, " ", null, null, false), CancellationToken.None)).Outcome);
        Assert.Equal("wrong", (await save.HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, "Feed", null, new string('t', 59), false), CancellationToken.None)).Outcome);
        Assert.Equal("missing", (await save.HandleAsync(new SaveLinkedInPostCommand("no-such-post", "Feed", null, null, false), CancellationToken.None)).Outcome);
        var carousel = new SaveLinkedInCarouselHandler(kit.Store, kit.Blog, kit.Files, kit.Tools);
        Assert.Equal("wrong", (await carousel.HandleAsync(new SaveLinkedInCarouselCommand(LinkedInKit.Slug, LinkedInKit.Pdf(), "image/png"), CancellationToken.None)).Outcome);
        Assert.Equal("wrong", (await carousel.HandleAsync(new SaveLinkedInCarouselCommand(LinkedInKit.Slug, "<html>"u8.ToArray(), "application/pdf"), CancellationToken.None)).Outcome);
        Assert.Equal("kept", (await carousel.HandleAsync(new SaveLinkedInCarouselCommand(LinkedInKit.Slug, LinkedInKit.Pdf(7), "application/pdf"), CancellationToken.None)).Outcome);
        var parts = (await kit.Store.PartsAsync(id, CancellationToken.None))!;
        Assert.Equal(("Feed", "Comment", "Title", 7), (parts.FeedText, parts.FirstComment, parts.DocumentTitle, parts.CarouselPages));
        Assert.StartsWith("linkedin/", parts.CarouselPdf, StringComparison.Ordinal);
        Assert.NotNull(await kit.Files.OpenAsync(parts.CarouselPdf!, CancellationToken.None));
        Assert.Empty(kit.LinkedIn.Calls);
        Assert.Equal("unavailable", (await new SaveLinkedInPostHandler(new LinkedInKit(ready: false).Store, kit.Blog, kit.Tools).HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, "F", null, null, false), CancellationToken.None)).Outcome);
    }

    [Fact]
    public async Task The_dry_run_shows_the_exact_bodies_and_the_refusals_before_any_secret_and_sends_nothing()
    {
        var kit = new LinkedInKit(setUp: false);
        await kit.DraftAsync(feed: "Why (really) #DevOps", comment: "Links (two) #here");
        var (run, refused) = await new DryRunLinkedInHandler(kit.Store, kit.Blog, kit.Files, kit.Tools).HandleAsync(new DryRunLinkedInQuery(LinkedInKit.Slug), CancellationToken.None);
        Assert.Null(refused);
        Assert.Equal(@"Why \(really\) {hashtag|\#|DevOps}", run!.Body["commentary"]!.GetValue<string>());
        Assert.Equal("Links (two) #here", run.Comment);
        Assert.Equal(("Why a token lasts 60 days", 5), (run.Title, run.Pages));
        Assert.Equal(["not_set_up"], run.Refusals);
        Assert.Equal(64, run.BodyHash.Length);
        Assert.Empty(kit.LinkedIn.Calls);
    }

    [Fact]
    public async Task A_post_that_went_out_by_the_browser_is_already_posted_and_never_sent_again()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync(linkedInUrl: "https://www.linkedin.com/feed/update/urn:li:activity:7532794635329359872/");
        var done = await kit.PublishAsync();
        Assert.Equal(["already_posted"], done.Refusals);
        Assert.Empty(kit.LinkedIn.Calls);
    }

    public static TheoryData<string, Func<LinkedInKit, Task>> Refusals => new()
    {
        { "not_connected", kit => kit.DraftAsync() },
        { "lapsed", async kit => { await kit.ConnectAsync(at: LinkedInKit.Monday.AddDays(-61)); await kit.DraftAsync(); } },
        { "tags_people", async kit => { await kit.ConnectAsync(); await kit.DraftAsync(tagsPeople: true); } },
        { "text_too_long", async kit => { await kit.ConnectAsync(); await kit.DraftAsync(feed: new string('w', 3001)); } },
        { "comment_too_long", async kit => { await kit.ConnectAsync(); await kit.DraftAsync(comment: new string('c', 1251)); } },
        { "documents_off", async kit => { await kit.ConnectAsync(documents: false); await kit.DraftAsync(); } },
        { "no_carousel", async kit => { await kit.ConnectAsync(); await kit.PostAsync(); await new SaveLinkedInPostHandler(kit.Store, kit.Blog, kit.Tools).HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, "F", null, null, false), CancellationToken.None); } },
        { "title_too_long", async kit => { await kit.ConnectAsync(); int id = await kit.DraftAsync(); await kit.Store.KeepPartsAsync((await kit.Store.PartsAsync(id, CancellationToken.None))! with { DocumentTitle = new string('t', 59) }, CancellationToken.None); } },
        { "no_text", async kit => { await kit.ConnectAsync(); int id = await kit.DraftAsync(); await kit.Store.KeepPartsAsync((await kit.Store.PartsAsync(id, CancellationToken.None))! with { FeedText = "" }, CancellationToken.None); } },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Each_refusal_stops_the_publish_before_anything_is_sent_and_says_why(string reason, Func<LinkedInKit, Task> arrange)
    {
        var kit = new LinkedInKit();
        await arrange(kit);
        var done = await kit.PublishAsync();
        Assert.Contains(reason, done.Refusals);
        Assert.Empty(kit.LinkedIn.Calls);
        Assert.Equal(LinkedInRefusals.Sentence(done.Refusals[0]), done.Sentence);
        Assert.StartsWith(done.Sentence, (await kit.Store.PartsAsync(1, CancellationToken.None))!.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Before_set_up_publish_refuses_not_set_up()
    {
        var kit = new LinkedInKit(setUp: false);
        await kit.DraftAsync();
        Assert.Equal("not_set_up", (await kit.PublishAsync()).Refusals[0]);
    }

    [Fact]
    public async Task A_post_changed_since_the_dry_run_is_refused_and_the_shown_one_goes()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        string shown = await kit.HashAsync();
        await new SaveLinkedInPostHandler(kit.Store, kit.Blog, kit.Tools).HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, "Changed after the dry run", "The first comment.", "Why a token lasts 60 days", false), CancellationToken.None);
        Assert.Equal(["changed_since_dry_run"], (await kit.PublishAsync(shown)).Refusals);
        Assert.Equal(["changed_since_dry_run"], (await kit.PublishAsync("")).Refusals);
        Assert.Empty(kit.LinkedIn.Calls);
        Assert.Empty((await kit.PublishAsync()).Refusals);
    }

    [Fact]
    public async Task Publish_uploads_posts_links_the_blog_post_keeping_its_pictures_and_comments_once()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        int id = await kit.DraftAsync();
        kit.LinkedIn.Statuses.Enqueue(new("PROCESSING", 200));
        var done = await new PublishLinkedInHandler(kit.Store, kit.Blog, kit.Files, kit.LinkedIn, kit.Tools).HandleAsync(new PublishLinkedInCommand(LinkedInKit.Slug, await kit.HashAsync()), CancellationToken.None);
        Assert.Empty(done.Refusals);
        Assert.Equal("https://www.linkedin.com/feed/update/urn:li:share:7600000000000000001/", done.Url);
        Assert.Equal(("added", "The post is live and the first comment is on it."), (done.Comment, done.Sentence));
        Assert.Equal(["document", "post", "blog", "comment"], done.Steps.Select(s => s.Key));
        Assert.Equal(["initializeUpload", "upload", "documentStatus", "documentStatus", "post", "comment:rest"], kit.LinkedIn.Calls);
        Assert.Contains("\"id\":\"urn:li:document:D1\"", kit.LinkedIn.LastPostBody, StringComparison.Ordinal);
        Assert.Equal("the-test-token", kit.LinkedIn.LastToken);
        var post = (await kit.Blog.PostAsync(LinkedInKit.Slug, CancellationToken.None))!;
        Assert.Equal((done.Url, 2, "The body."), (post.LinkedInUrl, post.Images.Count, post.Body));
        var parts = (await kit.Store.PartsAsync(id, CancellationToken.None))!;
        Assert.Equal(("posted", "added", "urn:li:document:D1"), (parts.Status, parts.CommentState, parts.DocumentUrn));
        Assert.Equal("rest", (await kit.Store.ConnectionAsync(CancellationToken.None))!.CommentRoute);
        Assert.Equal(["already_posted"], (await kit.PublishAsync()).Refusals);
        Assert.Single(kit.LinkedIn.Calls, c => c == "post");
    }

    [Theory]
    [InlineData("initializeUpload")]
    [InlineData("upload")]
    [InlineData("documentStatus")]
    [InlineData("post")]
    [InlineData("comment:rest")]
    public async Task A_crash_at_any_step_carries_on_from_the_first_step_not_recorded_and_never_posts_twice(string crashAt)
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        string hash = await kit.HashAsync();
        kit.LinkedIn.CrashAt = crashAt;
        await Assert.ThrowsAsync<InvalidOperationException>(() => kit.PublishAsync(hash));
        var done = await kit.PublishAsync(hash);
        Assert.Empty(done.Refusals);
        Assert.Equal("added", done.Comment);
        // A crash before the post's call left nothing on LinkedIn, so only that one call is made again.
        Assert.Equal(crashAt == "post" ? 2 : 1, kit.LinkedIn.Calls.Count(c => c == "post"));
        Assert.Equal(1, kit.LinkedIn.Calls.Count(c => c == "initializeUpload") - (crashAt is "initializeUpload" or "upload" or "documentStatus" ? 1 : 0));
        Assert.Equal(done.Url, (await kit.Blog.PostAsync(LinkedInKit.Slug, CancellationToken.None))!.LinkedInUrl);
    }

    [Fact]
    public async Task A_crash_after_the_post_was_recorded_links_and_comments_without_posting_again()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        string hash = await kit.HashAsync();
        kit.LinkedIn.CrashAt = "comment:rest";
        await Assert.ThrowsAsync<InvalidOperationException>(() => kit.PublishAsync(hash));
        Assert.Equal(1, kit.LinkedIn.Calls.Count(c => c == "post"));
        var done = await kit.PublishAsync(hash);
        Assert.Equal(["comment"], done.Steps.Select(s => s.Key));
        Assert.Equal(1, kit.LinkedIn.Calls.Count(c => c == "post"));
    }

    [Fact]
    public async Task A_post_whose_answer_never_came_back_holds_everything_until_it_is_settled()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        int id = await kit.DraftAsync();
        kit.LinkedIn.Post = new(null, 0, Unknown: true, Error: "LinkedIn did not answer: TaskCanceledException");
        Assert.Equal(["outcome_unknown"], (await kit.PublishAsync()).Refusals);
        Assert.Equal("unknown", (await kit.Store.PartsAsync(id, CancellationToken.None))!.Status);
        kit.LinkedIn.Post = new("urn:li:share:2", 201);
        Assert.Contains("outcome_unknown", (await kit.PublishAsync()).Refusals);
        Assert.Equal(1, kit.LinkedIn.Calls.Count(c => c == "post"));

        var settle = new SettleLinkedInHandler(kit.Store, kit.Blog, kit.Tools);
        Assert.Equal("wrong", (await settle.HandleAsync(new SettleLinkedInCommand(LinkedInKit.Slug, "posted", null), CancellationToken.None)).Outcome);
        Assert.Equal("nothing", (await settle.HandleAsync(new SettleLinkedInCommand(LinkedInKit.Slug, "comment_added", null), CancellationToken.None)).Outcome);
        Assert.Equal("kept", (await settle.HandleAsync(new SettleLinkedInCommand(LinkedInKit.Slug, "posted", "urn:li:share:7600000000000000009"), CancellationToken.None)).Outcome);
        Assert.Equal("https://www.linkedin.com/feed/update/urn:li:share:7600000000000000009/", (await kit.Blog.PostAsync(LinkedInKit.Slug, CancellationToken.None))!.LinkedInUrl);
        var done = await kit.PublishAsync();
        Assert.Equal(["comment"], done.Steps.Select(s => s.Key));
        Assert.Equal("added", done.Comment);
        Assert.Equal(1, kit.LinkedIn.Calls.Count(c => c == "post"));
    }

    [Fact]
    public async Task Settled_as_not_posted_the_post_may_go_again()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        kit.LinkedIn.Post = new(null, 503, Unknown: true);
        await kit.PublishAsync();
        Assert.Equal("kept", (await new SettleLinkedInHandler(kit.Store, kit.Blog, kit.Tools).HandleAsync(new SettleLinkedInCommand(LinkedInKit.Slug, "not_posted", null), CancellationToken.None)).Outcome);
        kit.LinkedIn.Post = new("urn:li:share:3", 201);
        Assert.Empty((await kit.PublishAsync()).Refusals);
    }

    [Fact]
    public async Task A_comment_whose_answer_never_came_back_is_unknown_then_settled_as_missing_and_added_once()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        kit.LinkedIn.Comments["rest"] = new(null, 0, Unknown: true);
        var done = await kit.PublishAsync();
        Assert.Equal("unknown", done.Comment);
        Assert.Contains("outcome_unknown", (await kit.PublishAsync()).Refusals);
        Assert.Equal("kept", (await new SettleLinkedInHandler(kit.Store, kit.Blog, kit.Tools).HandleAsync(new SettleLinkedInCommand(LinkedInKit.Slug, "comment_missing", null), CancellationToken.None)).Outcome);
        kit.LinkedIn.Comments["rest"] = new("urn:li:comment:1", 201);
        Assert.Equal("added", (await kit.PublishAsync()).Comment);
        Assert.Equal(2, kit.LinkedIn.Calls.Count(c => c == "comment:rest"));
    }

    [Fact]
    public async Task A_comment_refused_on_both_routes_leaves_the_post_live_and_moves_the_comment_to_the_browser_for_good()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        kit.LinkedIn.Comments["rest"] = new(null, 403, Error: "LinkedIn answered 403: ACCESS_DENIED");
        kit.LinkedIn.Comments["v2"] = new(null, 403);
        var done = await kit.PublishAsync();
        Assert.Equal(("refused", LinkedInDraft.CommentByBrowser), (done.Comment, done.Sentence));
        Assert.NotNull(done.Url);
        Assert.Equal(["comment:rest", "comment:v2"], kit.LinkedIn.Calls.Where(c => c.StartsWith("comment", StringComparison.Ordinal)));
        Assert.Equal("browser", (await kit.Store.ConnectionAsync(CancellationToken.None))!.CommentRoute);
        var (run, _) = await new DryRunLinkedInHandler(kit.Store, kit.Blog, kit.Files, kit.Tools).HandleAsync(new DryRunLinkedInQuery(LinkedInKit.Slug), CancellationToken.None);
        Assert.Equal(LinkedInDraft.CommentByBrowser, run!.CommentPlan);
    }

    [Fact]
    public async Task The_older_comment_route_is_kept_when_it_is_the_one_that_worked()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        kit.LinkedIn.Comments["rest"] = new(null, 403);
        Assert.Equal("added", (await kit.PublishAsync()).Comment);
        Assert.Equal("v2", (await kit.Store.ConnectionAsync(CancellationToken.None))!.CommentRoute);
    }

    [Theory]
    [InlineData(401, "lapsed")]
    [InlineData(403, "document_refused")]
    [InlineData(426, "version_retired")]
    public async Task LinkedIn_s_refusal_of_the_upload_sends_no_post_and_a_401_marks_the_connection_lapsed(int status, string reason)
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync();
        kit.LinkedIn.Slot = new(null, status, Error: $"LinkedIn answered {status}");
        Assert.Equal([reason], (await kit.PublishAsync()).Refusals);
        Assert.DoesNotContain("post", kit.LinkedIn.Calls);
        var connection = (await kit.Store.ConnectionAsync(CancellationToken.None))!;
        Assert.Equal(reason == "lapsed", connection.SealedToken is null);
    }

    [Fact]
    public async Task A_document_LinkedIn_could_not_process_and_a_refused_post_say_so_and_post_nothing()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        int id = await kit.DraftAsync();
        kit.LinkedIn.Statuses.Enqueue(new("PROCESSING_FAILED", 200));
        Assert.Equal(["document_refused"], (await kit.PublishAsync()).Refusals);
        kit.LinkedIn.Post = new(null, 422, Error: "LinkedIn answered 422: INVALID_CONTENT");
        Assert.Equal(["post_refused"], (await kit.PublishAsync()).Refusals);
        var parts = (await kit.Store.PartsAsync(id, CancellationToken.None))!;
        Assert.Equal("refused", parts.Status);
        Assert.Contains("INVALID_CONTENT", parts.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_posted_row_refuses_a_change()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        await kit.DraftAsync(comment: null);
        Assert.Equal("The post is live.", (await kit.PublishAsync()).Sentence);
        Assert.Equal("posted", (await new SaveLinkedInPostHandler(kit.Store, kit.Blog, kit.Tools).HandleAsync(new SaveLinkedInPostCommand(LinkedInKit.Slug, "New", null, null, false), CancellationToken.None)).Outcome);
        Assert.Equal("posted", (await new SaveLinkedInCarouselHandler(kit.Store, kit.Blog, kit.Files, kit.Tools).HandleAsync(new SaveLinkedInCarouselCommand(LinkedInKit.Slug, LinkedInKit.Pdf(), "application/pdf"), CancellationToken.None)).Outcome);
        var last = await kit.Store.LastPostAsync(CancellationToken.None);
        Assert.Equal("What a 60-day token costs me", last!.Title);
    }
}
