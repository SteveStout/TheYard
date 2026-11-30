// LinkedIn's API over HTTP (ADR: LinkedIn posting through the self-serve API): the one adapter behind ILinkedInClient,
// on the process's shared pool. Every versioned call carries LinkedIn-Version and X-Restli-Protocol-Version. Nothing
// here logs: the token is a header on the way out and never written anywhere. A post or a comment whose answer never
// came back (a timeout, a dropped connection or a 5xx after the body went) is answered as unknown, never as failed.
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TheYard.Application.Features.Blog;
using TheYard.Domain.Features.Blog;
using TheYard.Infrastructure.Shared.Http;

namespace TheYard.Infrastructure.Features.Blog;

/// <summary>LinkedIn's API.</summary>
/// <param name="clientId">The app's client id.</param>
/// <param name="clientSecret">The app's client secret; sent only in the token call's form body.</param>
public sealed class HttpLinkedInClient(string clientId, string clientSecret) : ILinkedInClient
{
    private static Outbound Http() => OutboundHttp.Client(TimeSpan.FromSeconds(30));

    /// <summary>Trades a code for the token.</summary>
    /// <param name="code">The code.</param>
    /// <param name="redirect">The callback address.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<LinkedInToken>> TokenAsync(string code, string redirect, CancellationToken cancellation)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, LinkedInApi.TokenAddress)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["redirect_uri"] = redirect,
            }),
        };
        return SendAsync(request, false, (answer, json) => new LinkedInToken(
            json.GetProperty("access_token").GetString()!, json.GetProperty("expires_in").GetInt64(),
            json.TryGetProperty("scope", out var scope) ? scope.GetString() ?? "" : ""), cancellation);
    }

    /// <summary>The member the token belongs to.</summary>
    /// <param name="token">The token.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<LinkedInMember>> MemberAsync(string token, CancellationToken cancellation) =>
        SendAsync(Bearer(HttpMethod.Get, LinkedInApi.UserInfoAddress, token, false), false, (answer, json) =>
            new LinkedInMember(json.GetProperty("sub").GetString()!, json.TryGetProperty("name", out var name) ? name.GetString() ?? "" : ""), cancellation);

    /// <summary>Asks for an upload slot.</summary>
    /// <param name="token">The token.</param>
    /// <param name="owner">The owner's urn.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<LinkedInUploadSlot>> InitializeUploadAsync(string token, string owner, CancellationToken cancellation)
    {
        var request = Bearer(HttpMethod.Post, LinkedInApi.RestRoot + "/documents?action=initializeUpload", token, true);
        request.Content = Json(JsonSerializer.Serialize(new { initializeUploadRequest = new { owner } }));
        return SendAsync(request, false, (answer, json) =>
        {
            var value = json.GetProperty("value");
            return new LinkedInUploadSlot(new Uri(value.GetProperty("uploadUrl").GetString()!), value.GetProperty("document").GetString()!);
        }, cancellation);
    }

    /// <summary>PUTs the PDF to the slot.</summary>
    /// <param name="token">The token.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="pdf">The file.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<string>> UploadAsync(string token, Uri slot, byte[] pdf, CancellationToken cancellation)
    {
        var request = Bearer(HttpMethod.Put, slot.ToString(), token, false);
        request.Content = new ByteArrayContent(pdf);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return SendAsync(request, false, (answer, json) => "uploaded", cancellation, readsBody: false);
    }

    /// <summary>A document's status.</summary>
    /// <param name="token">The token.</param>
    /// <param name="document">The document's urn.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<string>> DocumentStatusAsync(string token, string document, CancellationToken cancellation) =>
        SendAsync(Bearer(HttpMethod.Get, LinkedInApi.RestRoot + "/documents/" + Uri.EscapeDataString(document), token, true), false,
            (answer, json) => json.GetProperty("status").GetString()!, cancellation);

    /// <summary>Makes the post; its urn is in x-restli-id.</summary>
    /// <param name="token">The token.</param>
    /// <param name="body">The body.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<string>> CreatePostAsync(string token, string body, CancellationToken cancellation)
    {
        var request = Bearer(HttpMethod.Post, LinkedInApi.RestRoot + "/posts", token, true);
        request.Content = Json(body);
        return SendAsync(request, true, (answer, json) => RestliId(answer), cancellation, readsBody: false);
    }

    /// <summary>Adds a comment by the versioned route or the older one.</summary>
    /// <param name="token">The token.</param>
    /// <param name="route">rest or v2.</param>
    /// <param name="post">The post's urn.</param>
    /// <param name="body">The body.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    public Task<LinkedInAnswer<string>> CommentAsync(string token, string route, string post, string body, CancellationToken cancellation)
    {
        string root = route == "v2" ? LinkedInApi.V2Root : LinkedInApi.RestRoot;
        var request = Bearer(HttpMethod.Post, root + "/socialActions/" + Uri.EscapeDataString(post) + "/comments", token, route != "v2");
        request.Content = Json(body);
        return SendAsync(request, true, (answer, json) => RestliId(answer), cancellation, readsBody: false);
    }

    /// <summary>The new entity's id from x-restli-id; "made" when LinkedIn sent none.</summary>
    private static string RestliId(HttpResponseMessage answer) =>
        answer.Headers.TryGetValues("x-restli-id", out var ids) ? ids.First() : "made";

    private static HttpRequestMessage Bearer(HttpMethod method, string address, string token, bool versioned)
    {
        var request = new HttpRequestMessage(method, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (versioned)
        {
            request.Headers.Add("LinkedIn-Version", LinkedInApi.Version);
            request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
        }
        return request;
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    /// <summary>
    /// Sends one call and reads its answer. A call that changes LinkedIn (<paramref name="changes"/>) whose answer never
    /// came back, or came back 5xx, is unknown; any other failure is a status and LinkedIn's words, clipped.
    /// </summary>
    private static async Task<LinkedInAnswer<T>> SendAsync<T>(HttpRequestMessage request, bool changes, Func<HttpResponseMessage, JsonElement, T> read, CancellationToken cancellation, bool readsBody = true)
    {
        using var sent = request;
        try
        {
            using var http = Http();
            using var answer = await http.SendAsync(sent, cancellation);
            int status = (int)answer.StatusCode;
            if (!answer.IsSuccessStatusCode)
            {
                string words = await answer.Content.ReadAsStringAsync(cancellation);
                string error = $"LinkedIn answered {status}: {(words.Length > 200 ? words[..200] : words)}";
                return new LinkedInAnswer<T>(default, status, changes && status >= 500, error);
            }
            using var json = readsBody ? JsonDocument.Parse(await answer.Content.ReadAsStringAsync(cancellation)) : JsonDocument.Parse("{}");
            return new LinkedInAnswer<T>(read(answer, json.RootElement), status);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellation.IsCancellationRequested)
        {
            return new LinkedInAnswer<T>(default, 0, changes, "LinkedIn did not answer: " + ex.GetType().Name);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return new LinkedInAnswer<T>(default, 0, changes, "LinkedIn's answer could not be read: " + ex.GetType().Name);
        }
    }
}
