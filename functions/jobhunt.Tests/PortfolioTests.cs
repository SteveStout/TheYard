using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// One Portfolio builder for every email: the reconnect's seven links and its HTML block are the shared Portfolio's, so a
/// reply draft and a reconnect carry the same block for the same code; and LinkCodes, the shared minting on the share, reads
/// every code taken and spools one row a code under the lane that minted it. The share is a throwaway folder.
/// </summary>
public sealed class PortfolioTests
{
    [Fact]
    public void The_reconnect_and_a_reply_draft_carry_the_one_block()
    {
        Assert.Equal(Portfolio.Links("abc123"), ReconnectTemplate.Links("abc123"));
        var reconnect = ReconnectTemplate.Render("Pat", "the role", "Role", ReconnectQuestion.Remote, "abc123");
        var reply = ReplyDraftBody.Mail(ReplyDraftBody.Read("Pat,\n\nThursday works.\n\nThanks,\nSteve")!, "abc123");
        Assert.Contains(Portfolio.Html("abc123"), reconnect.Html, StringComparison.Ordinal);
        Assert.Contains(Portfolio.Html("abc123"), reply.Html, StringComparison.Ordinal);
        Assert.Contains(string.Join("\n", Portfolio.Lines("abc123")), reconnect.Text, StringComparison.Ordinal);
        Assert.Contains(string.Join("\n", Portfolio.Lines("abc123")), reply.Text, StringComparison.Ordinal);
        Assert.Equal(BlogLine.Site, Portfolio.Site);
    }

    [Fact]
    public void The_block_is_a_bold_heading_over_seven_bold_labels_that_never_print_an_address()
    {
        string html = Portfolio.Html("abc123");
        Assert.StartsWith("<div><b>Portfolio</b></div><ul><li><a href=\"https://theyard.stevenstout.biz/?view=review&amp;r=abc123\"><b>Resume</b></a></li>", html, StringComparison.Ordinal);
        Assert.Contains("<li><a href=\"https://theyard.stevenstout.biz/api/go/linkedin?r=abc123\"><b>LinkedIn</b></a> ✓ identity verified</li>", html, StringComparison.Ordinal);
        Assert.EndsWith("<li><a href=\"https://theyard.stevenstout.biz/api/go/linkedin-recs?r=abc123\"><b>Recommendations</b></a></li></ul>", html, StringComparison.Ordinal);
        Assert.Equal(7, html.Split("<li>").Length - 1);
        Assert.DoesNotContain(">http", html, StringComparison.Ordinal);
        Assert.Equal("Recommendations -> https://theyard.stevenstout.biz/api/go/linkedin-recs?r=abc123", Portfolio.Lines("abc123")[^1]);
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
