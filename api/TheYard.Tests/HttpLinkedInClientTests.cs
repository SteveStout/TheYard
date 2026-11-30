using System.Net;
using System.Text;
using TheYard.Application.Features.Blog;
using TheYard.Infrastructure.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// LinkedIn's HTTP adapter (ADR: LinkedIn posting through the self-serve API) against recorded answers through the
/// pool's seam (OutboundHttp.RouteTo), so no socket opens and LinkedIn is never reached: each call's address, method,
/// headers and body as LinkedIn's docs give them, each answer read, a refusal kept with its status, and a post or a
/// comment whose answer never came back read as unknown, never as failed.
/// </summary>
public sealed class HttpLinkedInClientTests
{
    /// <summary>Answers each call with what the test set for its path, and writes every call down.</summary>
    private sealed class LinkedInPlayed : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        public Func<HttpRequestMessage, HttpResponseMessage> Answer { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
            return Answer(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json, string? restliId = null)
    {
        var answer = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (restliId is not null)
        {
            answer.Headers.Add("x-restli-id", restliId);
        }
        return answer;
    }

    private readonly HttpLinkedInClient _client = new("the-client-id", "the-client-secret");

    [Fact]
    public async Task The_token_call_posts_the_form_LinkedIn_asks_for_and_reads_the_60_days()
    {
        var played = new LinkedInPlayed { Answer = _ => Json(HttpStatusCode.OK, """{"access_token":"AQX","expires_in":5184000,"scope":"openid,profile,w_member_social"}""") };
        using var route = OutboundHttp.RouteTo(played);
        var token = await _client.TokenAsync("the-code", "https://theyard.stevenstout.biz/api/linkedin/callback", CancellationToken.None);
        Assert.True(token.Worked);
        Assert.Equal(("AQX", 5184000L), (token.Value!.AccessToken, token.Value.ExpiresIn));
        var (request, body) = played.Calls.Single();
        Assert.Equal((HttpMethod.Post, LinkedInApi.TokenAddress), (request.Method, request.RequestUri!.ToString()));
        Assert.Equal("grant_type=authorization_code&code=the-code&client_id=the-client-id&client_secret=the-client-secret&redirect_uri=https%3A%2F%2Ftheyard.stevenstout.biz%2Fapi%2Flinkedin%2Fcallback", body);
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task Userinfo_reads_the_member_with_the_bearer_token_and_no_version_header()
    {
        var played = new LinkedInPlayed { Answer = _ => Json(HttpStatusCode.OK, """{"sub":"abc123","name":"Steven W. Stout"}""") };
        using var route = OutboundHttp.RouteTo(played);
        var member = await _client.MemberAsync("AQX", CancellationToken.None);
        Assert.Equal(new LinkedInMember("abc123", "Steven W. Stout"), member.Value);
        var request = played.Calls.Single().Request;
        Assert.Equal(("Bearer", "AQX"), (request.Headers.Authorization!.Scheme, request.Headers.Authorization.Parameter));
        Assert.False(request.Headers.Contains("LinkedIn-Version"));
        Assert.Equal(LinkedInApi.UserInfoAddress, request.RequestUri!.ToString());
    }

    [Fact]
    public async Task The_document_calls_carry_the_version_and_read_the_slot_and_the_status()
    {
        var played = new LinkedInPlayed
        {
            Answer = request => request.Method == HttpMethod.Put ? new HttpResponseMessage(HttpStatusCode.Created)
                : request.Method == HttpMethod.Get ? Json(HttpStatusCode.OK, """{"status":"AVAILABLE"}""")
                : Json(HttpStatusCode.OK, """{"value":{"uploadUrl":"https://upload.example.test/slot?x=1","document":"urn:li:document:D9"}}"""),
        };
        using var route = OutboundHttp.RouteTo(played);
        var slot = await _client.InitializeUploadAsync("AQX", "urn:li:person:abc123", CancellationToken.None);
        Assert.Equal(new LinkedInUploadSlot(new Uri("https://upload.example.test/slot?x=1"), "urn:li:document:D9"), slot.Value);
        var put = await _client.UploadAsync("AQX", slot.Value!.UploadUrl, "%PDF-1.7"u8.ToArray(), CancellationToken.None);
        Assert.True(put.Worked);
        var status = await _client.DocumentStatusAsync("AQX", "urn:li:document:D9", CancellationToken.None);
        Assert.Equal("AVAILABLE", status.Value);

        var (init, initBody) = played.Calls[0];
        Assert.Equal("https://api.linkedin.com/rest/documents?action=initializeUpload", init.RequestUri!.ToString());
        Assert.Equal("""{"initializeUploadRequest":{"owner":"urn:li:person:abc123"}}""", initBody);
        Assert.Equal(["202611"], init.Headers.GetValues("LinkedIn-Version"));
        Assert.Equal(["2.0.0"], init.Headers.GetValues("X-Restli-Protocol-Version"));
        Assert.Equal((HttpMethod.Put, "%PDF-1.7"), (played.Calls[1].Request.Method, played.Calls[1].Body));
        Assert.Equal("https://api.linkedin.com/rest/documents/urn%3Ali%3Adocument%3AD9", played.Calls[2].Request.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task The_post_answers_its_urn_from_x_restli_id_and_a_comment_goes_by_the_route_asked()
    {
        var played = new LinkedInPlayed { Answer = request => Json(HttpStatusCode.Created, "", request.RequestUri!.AbsolutePath.EndsWith("/comments", StringComparison.Ordinal) ? "urn:li:comment:7" : "urn:li:share:42") };
        using var route = OutboundHttp.RouteTo(played);
        var post = await _client.CreatePostAsync("AQX", """{"author":"urn:li:person:abc123"}""", CancellationToken.None);
        Assert.Equal(("urn:li:share:42", 201), (post.Value, post.Status));
        Assert.Equal("""{"author":"urn:li:person:abc123"}""", played.Calls[0].Body);
        Assert.Equal("https://api.linkedin.com/rest/posts", played.Calls[0].Request.RequestUri!.ToString());

        var rest = await _client.CommentAsync("AQX", "rest", "urn:li:share:42", "{}", CancellationToken.None);
        var v2 = await _client.CommentAsync("AQX", "v2", "urn:li:share:42", "{}", CancellationToken.None);
        Assert.Equal(("urn:li:comment:7", "urn:li:comment:7"), (rest.Value, v2.Value));
        Assert.Equal("https://api.linkedin.com/rest/socialActions/urn%3Ali%3Ashare%3A42/comments", played.Calls[1].Request.RequestUri!.AbsoluteUri);
        Assert.Equal("https://api.linkedin.com/v2/socialActions/urn%3Ali%3Ashare%3A42/comments", played.Calls[2].Request.RequestUri!.AbsoluteUri);
        Assert.True(played.Calls[1].Request.Headers.Contains("LinkedIn-Version"));
        Assert.False(played.Calls[2].Request.Headers.Contains("LinkedIn-Version"));
    }

    [Fact]
    public async Task A_refusal_keeps_its_status_and_words_and_a_5xx_on_a_post_is_unknown_but_not_on_a_read()
    {
        var played = new LinkedInPlayed { Answer = _ => Json(HttpStatusCode.Forbidden, """{"status":403,"code":"ACCESS_DENIED"}""") };
        using var route = OutboundHttp.RouteTo(played);
        var refused = await _client.CommentAsync("AQX", "rest", "urn:li:share:1", "{}", CancellationToken.None);
        Assert.Equal((403, false, true), (refused.Status, refused.Unknown, refused.Forbidden));
        Assert.Contains("ACCESS_DENIED", refused.Error, StringComparison.Ordinal);

        played.Answer = _ => Json(HttpStatusCode.BadGateway, "upstream");
        Assert.True((await _client.CreatePostAsync("AQX", "{}", CancellationToken.None)).Unknown);
        Assert.False((await _client.DocumentStatusAsync("AQX", "urn:li:document:1", CancellationToken.None)).Unknown);

        played.Answer = _ => new HttpResponseMessage((HttpStatusCode)426);
        Assert.True((await _client.InitializeUploadAsync("AQX", "urn:li:person:1", CancellationToken.None)).VersionRetired);
        played.Answer = _ => Json(HttpStatusCode.Unauthorized, "{}");
        Assert.True((await _client.MemberAsync("AQX", CancellationToken.None)).Unauthorized);
    }

    [Fact]
    public async Task A_call_that_never_answers_is_unknown_for_a_post_and_an_unreadable_answer_is_no_value()
    {
        var played = new LinkedInPlayed { Answer = _ => throw new HttpRequestException("the connection dropped") };
        using var route = OutboundHttp.RouteTo(played);
        var post = await _client.CreatePostAsync("AQX", "{}", CancellationToken.None);
        Assert.Equal((0, true), (post.Status, post.Unknown));
        Assert.StartsWith("LinkedIn did not answer", post.Error, StringComparison.Ordinal);
        Assert.False((await _client.TokenAsync("c", "r", CancellationToken.None)).Unknown);

        played.Answer = _ => Json(HttpStatusCode.OK, "not json");
        var member = await _client.MemberAsync("AQX", CancellationToken.None);
        Assert.Null(member.Value);
        Assert.StartsWith("LinkedIn's answer could not be read", member.Error, StringComparison.Ordinal);
        played.Answer = _ => Json(HttpStatusCode.OK, """{"name":"no sub"}""");
        Assert.False((await _client.MemberAsync("AQX", CancellationToken.None)).Worked);
    }
}
