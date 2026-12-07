using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// One link in every email: the reconnect and a reply draft carry the same one link for the same code, the
/// review page, with no other address; and LinkCodes, the shared minting on the share, reads every code taken and spools
/// one row a code under the lane that minted it. The share is a throwaway folder.
/// </summary>
public sealed class PortfolioTests
{
    [Fact]
    public void The_reconnect_and_a_reply_draft_carry_the_one_link()
    {
        Assert.Equal(Portfolio.Link("abc123"), ReconnectTemplate.Link("abc123"));
        var reconnect = ReconnectTemplate.Render("Pat", "the role", "Role", ReconnectQuestion.Remote, "abc123");
        var reply = ReplyDraftBody.Mail(ReplyDraftBody.Read("Pat,\n\nThursday works.\n\nThanks,\nSteve")!, "abc123");
        foreach (var (text, html) in new[] { (reconnect.Text, reconnect.Html), (reply.Text, reply.Html) })
        {
            Assert.Contains(Portfolio.Html(null, "abc123"), html, StringComparison.Ordinal);
            Assert.Contains("\n" + Portfolio.Line(null, "abc123") + "\n", text, StringComparison.Ordinal);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "https?://"));
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "<a href="));
        }
        Assert.Equal(BlogLine.Site, Portfolio.Site);
    }

    [Fact]
    public void The_link_is_the_review_page_its_address_bare_in_the_plain_part_and_without_its_scheme_in_the_HTML()
    {
        Assert.Equal("https://theyard.stevenstout.biz/?view=review&r=abc123", Portfolio.Link("abc123"));
        Assert.Equal("You can confirm who I am and see my work in two minutes: https://theyard.stevenstout.biz/?view=review&r=abc123", Portfolio.Line("You can confirm who I am and see my work in two minutes:", "abc123"));
        Assert.Equal("<div><a href=\"https://theyard.stevenstout.biz/?view=review&amp;r=abc123\">theyard.stevenstout.biz/?view=review&amp;r=abc123</a></div>", Portfolio.Html(null, "abc123"));
        Assert.DoesNotContain(">http", Portfolio.Html("Lead:", "abc123"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LinkCodes_reads_every_code_taken_and_spools_one_row_under_the_lane_that_minted_it()
    {
        using var scratch = new Scratch();
        scratch.Write(RefCodes.Tokens, RefCodes.Header + "\nabc123,Pat,,Email,,t0,2026-11-01T00:00:00Z,NetworkLogPass\n");
        var codes = new LinkCodes(scratch.Store);
        await codes.SpoolAsync("def456", "Sam Reed", "", "LinkedIn", "t9", ReplyDraft.CodeLane, new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero), CancellationToken.None);

        Assert.Equal(["abc123", "def456"], (await codes.TakenAsync(CancellationToken.None)).Order(StringComparer.Ordinal));
        Assert.Equal(RefCodes.Header + "\r\ndef456,Sam Reed,,LinkedIn,,t9,2026-11-30T20:00:00Z,ReplyDraft\r\n", scratch.Text("inbox/link-tokens/20261130-200000Z-ReplyDraft-def456.csv"));
    }
}
