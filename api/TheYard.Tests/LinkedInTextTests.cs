namespace TheYard.Tests;

/// <summary>
/// The feed text as LinkedIn's Posts API reads it (ADR: LinkedIn posting through the self-serve API): every Little Text
/// Format character escaped once, a hashtag written as LinkedIn's template, and everything else, the blank lines, the
/// apostrophes, the emoji and the Unicode bold, passing through. Held on the last three posts as they went out.
/// </summary>
public sealed class LinkedInTextTests
{
    [Theory]
    [InlineData("C# and .NET 10 (preview)", @"C\# and .NET 10 \(preview\)")]
    [InlineData("~$70 a month", @"\~$70 a month")]
    [InlineData("a_b", @"a\_b")]
    [InlineData("50% * 2", @"50% \* 2")]
    [InlineData("<T>", @"\<T\>")]
    [InlineData("[stated]", @"\[stated\]")]
    [InlineData("me@example.com", @"me\@example.com")]
    [InlineData("https://example.com/a_b~c(d)#top", @"https://example.com/a\_b\~c\(d\)\#top")]
    [InlineData("#1", @"\#1")]
    [InlineData("issue #12", @"issue \#12")]
    [InlineData("F# {x} | y \\ z", @"F\# \{x\} \| y \\ z")]
    [InlineData("#DevOps", @"{hashtag|\#|DevOps}")]
    [InlineData("Read on.\n\n#Azure #dotnet #DevOps", "Read on.\n\n{hashtag|\\#|Azure} {hashtag|\\#|dotnet} {hashtag|\\#|DevOps}")]
    [InlineData("#Windows11 and #AI_first", @"{hashtag|\#|Windows11} and {hashtag|\#|AI\_first}")]
    [InlineData("It's my dad's PC.", "It's my dad's PC.")]
    public void Every_reserved_character_is_escaped_once_and_a_hashtag_is_the_template(string feed, string commentary)
    {
        Assert.Equal(commentary, LinkedInText.Commentary(feed));
    }

    [Theory]
    [InlineData("translate1128-post.txt", "#SoftwareArchitecture #AI #EngineeringLeadership")]
    [InlineData("pcmaint1128-post.txt", "#Windows11 #CyberSecurity #DevOps")]
    [InlineData("bluegreen1127-post.txt", "#Azure #dotnet #DevOps")]
    public void The_last_three_posts_survive_whole(string file, string hashtags)
    {
        string feed = File.ReadAllText(Path.Combine(Repo.Root(), "api", "TheYard.Tests", "Fixtures", "linkedin", file));
        string commentary = LinkedInText.Commentary(feed);

        // The hashtag line is three templates, and nothing else in the post is.
        string[] tags = hashtags.Split(' ');
        Assert.Contains(string.Join(' ', tags.Select(t => @"{hashtag|\#|" + t[1..] + "}")), commentary, StringComparison.Ordinal);
        Assert.Equal(tags.Length, commentary.Split(@"{hashtag|").Length - 1);
        // Lines and blank lines pass through: the same count, the same blank ones.
        Assert.Equal(feed.Split('\n').Length, commentary.Split('\n').Length);
        Assert.Equal(feed.Split('\n').Select(string.IsNullOrWhiteSpace), commentary.Split('\n').Select(string.IsNullOrWhiteSpace));
        // Apostrophes, emoji and Unicode bold are not reserved and pass through as they are.
        Assert.Equal(feed.Count(c => c == '\''), commentary.Count(c => c == '\''));
        Assert.Equal(feed.Count(char.IsSurrogate), commentary.Count(char.IsSurrogate));
        // Taking the templates and the backslashes back out gives the post as written: escaped exactly once.
        Assert.Equal(feed, Unescape(commentary));
    }

    /// <summary>
    /// The blue-green post keeps its no-company rule without pointing at the job before this one: the Redis sessions and the
    /// 5-second flip were an earlier employer's, so the post says "an earlier job", on LinkedIn and in the blog body alike.
    /// </summary>
    [Theory]
    [InlineData("api/TheYard.Tests/Fixtures/linkedin/bluegreen1127-post.txt", 2)]
    [InlineData("data/blog/why-my-own-site-doesnt-run-blue-green-deploys.md", 3)]
    public void The_blue_green_post_says_an_earlier_job_and_never_my_previous_job(string file, int earlier)
    {
        string text = File.ReadAllText(Path.Combine([Repo.Root(), .. file.Split('/')]));
        Assert.DoesNotContain("my previous job", text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(earlier, System.Text.RegularExpressions.Regex.Count(text, "[Aa]t an earlier job"));
    }

    [Fact]
    public void A_parenthesis_and_an_underscore_in_a_real_post_line_are_escaped_and_read_back()
    {
        string line = "My portfolio site (TheYard) runs one container_image on Azure. #Azure";
        Assert.Equal(@"My portfolio site \(TheYard\) runs one container\_image on Azure. {hashtag|\#|Azure}", LinkedInText.Commentary(line));
        Assert.Equal(line, Unescape(LinkedInText.Commentary(line)));
    }

    [Fact]
    public void The_post_body_carries_the_commentary_once_and_the_comment_as_plain_text()
    {
        var body = LinkedInPostBody.Post("urn:li:person:abc", LinkedInText.Commentary("(a) #B"), "A title", "urn:li:document:D1");
        Assert.Equal(@"\(a\) {hashtag|\#|B}", body["commentary"]!.GetValue<string>());
        Assert.Equal("PUBLIC", body["visibility"]!.GetValue<string>());
        Assert.Equal("MAIN_FEED", body["distribution"]!["feedDistribution"]!.GetValue<string>());
        Assert.Equal("urn:li:document:D1", body["content"]!["media"]!["id"]!.GetValue<string>());
        Assert.Equal("PUBLISHED", body["lifecycleState"]!.GetValue<string>());
        var comment = LinkedInPostBody.Comment("urn:li:person:abc", "urn:li:share:1", "Links (two) #here");
        Assert.Equal("Links (two) #here", comment["message"]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void The_hash_moves_with_any_part_and_a_pdf_s_pages_are_read_from_its_page_tree()
    {
        byte[] pdf = LinkedInKit.Pdf(9);
        string hash = LinkedInPostBody.Hash("c", "m", "t", pdf);
        Assert.Equal(hash, LinkedInPostBody.Hash("c", "m", "t", LinkedInKit.Pdf(9)));
        Assert.NotEqual(hash, LinkedInPostBody.Hash("c ", "m", "t", pdf));
        Assert.NotEqual(hash, LinkedInPostBody.Hash("c", "m.", "t", pdf));
        Assert.NotEqual(hash, LinkedInPostBody.Hash("c", "m", "t2", pdf));
        Assert.NotEqual(hash, LinkedInPostBody.Hash("c", "m", "t", LinkedInKit.Pdf(8)));
        Assert.NotEqual(LinkedInPostBody.Hash("ab", "", "t", []), LinkedInPostBody.Hash("a", "b", "t", []));
        Assert.Equal(9, LinkedInPostBody.Pages(pdf));
        Assert.Null(LinkedInPostBody.Pages("not a pdf"u8.ToArray()));
    }

    [Theory]
    [InlineData("not_set_up", "The LinkedIn app is not set up yet, so this post goes by the browser.")]
    [InlineData("not_connected", "Nobody is connected yet, so this post goes by the browser.")]
    [InlineData("lapsed", "The LinkedIn connection has lapsed, so this post goes by the browser until it is renewed.")]
    [InlineData("tags_people", "Tagging a person needs the browser.")]
    [InlineData("no_carousel", "No carousel PDF is saved for this post.")]
    [InlineData("no_text", "No feed text is saved for this post.")]
    [InlineData("text_too_long", "The feed text is over 3,000 characters, the most LinkedIn's composer takes.")]
    [InlineData("title_too_long", "The document title is over 58 characters.")]
    [InlineData("comment_too_long", "The first comment is over 1,250 characters.")]
    [InlineData("changed_since_dry_run", "The post changed since the dry run, so run the dry run again and show it.")]
    [InlineData("already_posted", "This post is already on LinkedIn, so it is never sent again.")]
    [InlineData("documents_off", "LinkedIn refused the carousel upload at connect, so the carousel goes by the browser.")]
    [InlineData("outcome_unknown", "A call's answer never came back, so read the live post and settle it before anything else is sent.")]
    [InlineData("document_refused", "LinkedIn would not take the carousel, so the carousel needs the browser.")]
    [InlineData("post_refused", "LinkedIn refused the post; its answer is in last_error.")]
    [InlineData("version_retired", "LinkedIn says this API version is retired; the version constant needs a bump.")]
    [InlineData("something_new", "something_new")]
    public void Every_refusal_has_its_plain_sentence(string reason, string sentence)
    {
        Assert.Equal(sentence, LinkedInRefusals.Sentence(reason));
    }

    [Fact]
    public void A_live_post_is_any_address_but_the_pending_placeholder()
    {
        Assert.True(LinkedInRefusals.IsLivePost("https://www.linkedin.com/feed/update/urn:li:activity:1/"));
        Assert.False(LinkedInRefusals.IsLivePost("https://www.linkedin.com/in/stevenwstout/recent-activity/all/?pending=a-post"));
        Assert.False(LinkedInRefusals.IsLivePost(" "));
        Assert.Equal("2026-11", LinkedInApi.VersionLabel);
        Assert.True(LinkedInReasons.IsCancel("user_cancelled_login"));
        Assert.False(LinkedInReasons.IsCancel(null));
    }

    /// <summary>The commentary read back as text: each template its #word, each backslash dropped.</summary>
    private static string Unescape(string commentary)
    {
        string text = System.Text.RegularExpressions.Regex.Replace(commentary, @"\{hashtag\|\\#\|((?:\\.|[^}])*)\}", m => "#" + m.Groups[1].Value);
        return System.Text.RegularExpressions.Regex.Replace(text, @"\\(.)", "$1");
    }
}
