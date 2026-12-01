using System.Text.Json;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A session's email reaches Gmail with links that open: a request written to outbox/drafts is placed once as a Gmail draft
/// by a writer that has no send, its placed file holding the draft id, or refused with its reason and no draft; a request
/// that replaces a draft deletes it only when this folder placed it; a dry pass touches nothing. Addresses are invented.
/// </summary>
public sealed class DraftDropTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 7, 0, 0, TimeSpan.Zero);

    private const string Body = "Dana,\n\nThe write-up is at https://example.com/notes.\n\nThanks,\nSteve";

    private static string Request(string to = "dana@example.com", string subject = "Notes from Tuesday", string text = Body, string html = "", string thread = "", string inReplyTo = "", string replaces = "") =>
        JsonSerializer.Serialize(new { to, subject, thread, in_reply_to = inReplyTo, html, text, lane = "chat1201", replaces });

    private static MemoryOutcomeInbox Mailbox(params InboxMessage[] more) => new([
        new InboxMessage("m1", "t1", "Dana Lee <dana@example.com>", "Notes from Tuesday", Now.AddHours(-2), "Could you send the notes?") { MessageId = "<dana-1@example.com>", References = "<steve-0@example.com>" },
        .. more]);

    private static async Task<DraftDropResult> Pass(MemoryShare share, Writer? writer, MemoryOutcomeInbox? inbox = null, int minutes = 0) =>
        await new DraftDropPass(share, inbox ?? Mailbox(), writer).RunAsync(Now.AddMinutes(minutes), CancellationToken.None);

    private static MemoryShare Drop(params (string Stem, string Json)[] requests)
    {
        var share = new MemoryShare();
        foreach (var (stem, json) in requests)
        {
            share.Put(DraftDrop.RequestPath(stem), json);
        }
        return share;
    }

    [Fact]
    public async Task A_clean_request_is_placed_once_and_its_placed_file_holds_the_draft()
    {
        var share = Drop(("20261201T065900Z-chat1201", Request()));
        var writer = new Writer();

        var first = await Pass(share, writer);

        Assert.Equal(new DraftDropResult(1, 1, 0, 0, 0), first);
        var (reply, mail) = Assert.Single(writer.Made);
        Assert.Equal(new ThreadReply("", "dana@example.com", "Notes from Tuesday", "", ""), reply);
        Assert.Equal(Body, mail.Text);
        Assert.Contains("<a href=\"https://example.com/notes\">https://example.com/notes</a>.", mail.Html, StringComparison.Ordinal);
        string placed = share.Text(DraftDrop.PlacedPath("20261201T065900Z-chat1201"));
        Assert.StartsWith("draft=d-1\nmessage=g-1\n", placed, StringComparison.Ordinal);
        Assert.Contains("read_back=clean\n", placed, StringComparison.Ordinal);
        Assert.Contains($"html_sha256={DraftDrop.Hash(mail.Html)}\n", placed, StringComparison.Ordinal);
        Assert.Contains("placed 20261201T065900Z-chat1201 as draft d-1, not sent", share.Text(DraftDrop.Log), StringComparison.Ordinal);

        var second = await Pass(share, writer, minutes: 5);
        Assert.Equal(new DraftDropResult(0, 0, 0, 0, 0), second);
        Assert.Single(writer.Made);
    }

    [Fact]
    public async Task A_reply_goes_into_the_answered_message_s_thread_with_its_headers_and_subject()
    {
        var share = Drop(("a-chat1201", Request(subject: "", inReplyTo: "m1")));
        var writer = new Writer();

        await Pass(share, writer);

        Assert.Equal(new ThreadReply("t1", "dana@example.com", "Re: Notes from Tuesday", "<dana-1@example.com>", "<steve-0@example.com> <dana-1@example.com>"), writer.Made.Single().Reply);
    }

    [Theory]
    [InlineData("not json", DraftDrop.Unreadable)]
    [InlineData("""{"to":"","subject":"s","text":"Dana,\n\nThanks,\nSteve"}""", DraftDrop.NoRecipient)]
    [InlineData("""{"to":"dana@example.com, kim@example.com","subject":"s","text":"Dana,\n\nThanks,\nSteve"}""", DraftDrop.Recipients)]
    [InlineData("""{"to":["dana@example.com","kim@example.com"],"subject":"s","text":"Dana,\n\nThanks,\nSteve"}""", DraftDrop.Recipients)]
    [InlineData("""{"to":"jobs@greenhouse.io","subject":"s","text":"Hi,\n\nThanks,\nSteve"}""", DraftDrop.Machine)]
    [InlineData("""{"to":"alerts@ziprecruiter.com","subject":"s","text":"Hi,\n\nThanks,\nSteve"}""", DraftDrop.Machine)]
    [InlineData("""{"to":"dana@example.com","subject":"","text":"Dana,\n\nThanks,\nSteve"}""", DraftDrop.NoSubject)]
    [InlineData("""{"to":"dana@example.com","subject":"s","text":"","html":"<div><br></div>"}""", DraftDrop.NoBody)]
    [InlineData("""{"to":"dana@example.com","subject":"s","text":"Dana,\n\nThanks,\nSteve","html":"<a href=\"https://www.google.com/url?q=https://example.com\">x</a>"}""", DraftDrop.Redirect)]
    [InlineData("""{"to":"dana@example.com","subject":"s","text":"Dana,\n\n[Note to Steve: check the time]\n\nThanks,\nSteve"}""", DraftDrop.Note)]
    [InlineData("""{"to":"dana@example.com","subject":"s","text":"OBJECTIVE: book the call\nDana,\n\nThanks,\nSteve"}""", DraftDrop.Note)]
    [InlineData("""{"to":"dana@example.com","subject":"s","text":"Dana,\n\nBest,\nSteve"}""", DraftDrop.SignOff)]
    [InlineData("""{"to":"dana@example.com","subject":"s","text":"Dana,\n\nThanks,\nSteven"}""", DraftDrop.SignOff)]
    public async Task Each_refusal_writes_its_reason_and_no_draft(string json, string reason)
    {
        var share = Drop(("r-chat1201", json));
        var writer = new Writer();

        var pass = await Pass(share, writer);

        Assert.Equal(new DraftDropResult(1, 0, 1, 0, 0), pass);
        Assert.Empty(writer.Made);
        Assert.StartsWith(reason, share.Text(DraftDrop.RefusedPath("r-chat1201")), StringComparison.Ordinal);
        Assert.False(share.Files.ContainsKey(DraftDrop.PlacedPath("r-chat1201")));
        Assert.Equal(new DraftDropResult(0, 0, 0, 0, 0), await Pass(share, writer, minutes: 5));
    }

    [Fact]
    public async Task A_thread_Steve_has_answered_since_or_another_thread_than_the_message_s_is_refused()
    {
        var inbox = Mailbox(new InboxMessage("m2", "t1", $"Steve <{HumanMail.Steve}>", "Re: Notes from Tuesday", Now.AddHours(-1), "Here they are"));
        var share = Drop(("a-chat1201", Request(inReplyTo: "m1")), ("b-chat1201", Request(inReplyTo: "m1", thread: "t9")));
        var writer = new Writer();

        await Pass(share, writer, inbox);

        Assert.Empty(writer.Made);
        Assert.StartsWith(DraftDrop.Answered, share.Text(DraftDrop.RefusedPath("a-chat1201")), StringComparison.Ordinal);
        Assert.StartsWith(DraftDrop.OtherThread, share.Text(DraftDrop.RefusedPath("b-chat1201")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replaces_deletes_a_draft_this_folder_placed_first_and_never_one_it_did_not()
    {
        var share = Drop(("a-chat1201", Request()));
        var writer = new Writer { Existing = { "r-steve" } };
        await Pass(share, writer);

        share.Put(DraftDrop.RequestPath("b-chat1201"), Request(replaces: "d-1"));
        share.Put(DraftDrop.RequestPath("c-chat1201"), Request(replaces: "r-steve"));
        var pass = await Pass(share, writer, minutes: 5);

        Assert.Equal(new DraftDropResult(2, 2, 0, 1, 0), pass);
        Assert.Equal(["d-1"], writer.Deleted);
        Assert.Contains("r-steve", writer.Existing);
        Assert.Equal(["create d-1", "delete d-1", "create d-2", "create d-3"], writer.Calls.Where(c => !c.StartsWith("read", StringComparison.Ordinal)));
        Assert.Contains("replaced=d-1\n", share.Text(DraftDrop.PlacedPath("b-chat1201")), StringComparison.Ordinal);
        Assert.Contains("replaced=\n", share.Text(DraftDrop.PlacedPath("c-chat1201")), StringComparison.Ordinal);
        Assert.Contains($"deleted={Now.AddMinutes(5):O} by b-chat1201", share.Text(DraftDrop.PlacedPath("a-chat1201")), StringComparison.Ordinal);
        Assert.Contains("r-steve was not placed by this folder and is left as it is", share.Text(DraftDrop.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_request_with_no_body_retires_only_the_folder_s_own_draft_and_a_refused_one_with_a_body_deletes_nothing()
    {
        var share = Drop(("a-chat1201", Request()));
        var writer = new Writer { Existing = { "r-steve" } };
        await Pass(share, writer);

        share.Put(DraftDrop.RequestPath("b-chat1201"), Request(text: "Dana,\n\nBest,\nSteve", replaces: "d-1"));
        share.Put(DraftDrop.RequestPath("c-chat1201"), Request(text: "", replaces: "r-steve"));
        await Pass(share, writer, minutes: 5);
        Assert.Empty(writer.Deleted);
        Assert.StartsWith(DraftDrop.SignOff, share.Text(DraftDrop.RefusedPath("b-chat1201")), StringComparison.Ordinal);
        Assert.StartsWith($"{DraftDrop.NoBody}; r-steve was not placed by this folder", share.Text(DraftDrop.RefusedPath("c-chat1201")), StringComparison.Ordinal);

        share.Put(DraftDrop.RequestPath("d-chat1201"), Request(text: "", replaces: "d-1"));
        var retire = await Pass(share, writer, minutes: 10);

        Assert.Equal(new DraftDropResult(1, 0, 1, 1, 0), retire);
        Assert.Equal(["d-1"], writer.Deleted);
        Assert.StartsWith($"{DraftDrop.NoBody}; deleted d-1, which a-chat1201 placed", share.Text(DraftDrop.RefusedPath("d-chat1201")), StringComparison.Ordinal);
        Assert.Single(writer.Made);
    }

    [Fact]
    public async Task A_dry_pass_touches_neither_Gmail_nor_the_share()
    {
        var share = new CountingStore(Drop(("a-chat1201", Request())));

        var pass = await new DraftDropPass(share, Mailbox(), null).RunAsync(Now, CancellationToken.None);

        Assert.Equal(new DraftDropResult(0, 0, 0, 0, 0), pass);
        Assert.Equal(0, share.Calls);
    }

    [Fact]
    public async Task A_folder_with_no_open_request_costs_one_call()
    {
        var inner = Drop(("a-chat1201", Request()));
        await Pass(inner, new Writer());
        var share = new CountingStore(inner);

        await new DraftDropPass(share, Mailbox(), new Writer()).RunAsync(Now, CancellationToken.None);

        Assert.Equal(1, share.Calls);
    }

    [Fact]
    public async Task A_wrapped_read_back_is_counted_as_a_defect_and_a_failed_create_is_answered_not_retried()
    {
        var share = Drop(("a-chat1201", Request()));
        var wrapped = await Pass(share, new Writer { Wrap = true });
        Assert.Equal(1, wrapped.Wrapped);
        Assert.Contains("read_back=wrapped\n", share.Text(DraftDrop.PlacedPath("a-chat1201")), StringComparison.Ordinal);
        Assert.Contains("read back wrapped, a defect", share.Text(DraftDrop.Log), StringComparison.Ordinal);

        share.Put(DraftDrop.RequestPath("b-chat1201"), Request());
        var failed = await Pass(share, new Writer { Fail = true }, minutes: 5);
        Assert.Equal(1, failed.Refused);
        Assert.StartsWith("failed: HttpRequestException: Gmail said no", share.Text(DraftDrop.RefusedPath("b-chat1201")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_drop_port_drafts_reads_and_deletes_and_never_sends()
    {
        var members = typeof(IDropDraftWriter).GetMethods().Select(m => m.Name).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["CreateDraftAsync", "DeleteDraftAsync", "ReadHtmlAsync"], members);
        Assert.DoesNotContain(typeof(DraftDropPass).GetConstructors().Single().GetParameters(), p => p.ParameterType == typeof(IMailSender) || p.ParameterType == typeof(IInbox));
    }

    /// <summary>A draft port that records each call; its drafts are d-1, d-2 and on, their messages g-1 and on.</summary>
    private sealed class Writer : IDropDraftWriter
    {
        public List<(ThreadReply Reply, ReplyMail Mail)> Made { get; } = [];

        public List<string> Deleted { get; } = [];

        public List<string> Calls { get; } = [];

        public HashSet<string> Existing { get; } = new(StringComparer.Ordinal);

        /// <summary>When true the read-back answers the HTML with its links wrapped, as the connector stores them.</summary>
        public bool Wrap { get; init; }

        /// <summary>When true Gmail refuses every draft.</summary>
        public bool Fail { get; init; }

        public Task<(string DraftId, string MessageId)> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct)
        {
            if (Fail)
            {
                throw new HttpRequestException("Gmail said no\nsecond line");
            }
            Made.Add((reply, mail));
            string id = $"d-{Made.Count}";
            Existing.Add(id);
            Calls.Add($"create {id}");
            return Task.FromResult((id, $"g-{Made.Count}"));
        }

        public Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct)
        {
            Calls.Add($"read {draftId}");
            string? html = Existing.Contains(draftId) ? Made[int.Parse(draftId[2..], System.Globalization.CultureInfo.InvariantCulture) - 1].Mail.Html : null;
            return Task.FromResult(Wrap && html is not null ? html.Replace("href=\"", "href=\"https://www.google.com/url?q=", StringComparison.Ordinal) : html);
        }

        public Task DeleteDraftAsync(string draftId, CancellationToken ct)
        {
            Calls.Add($"delete {draftId}");
            Deleted.Add(draftId);
            Existing.Remove(draftId);
            return Task.CompletedTask;
        }
    }
}
