using System.Text.RegularExpressions;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// One link in every message, and nothing attached (ADR-118, the addendum on one link in every message): Template B v2 is B v1 with
/// every word kept and its links list holding the Site line alone; every email the campaign renders now carries one link;
/// and no campaign email is built with an attachment. Every person and company here is made up.
/// </summary>
public sealed class OneLinkTests
{
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    private static CampaignTemplate Template(string id, string version) => CampaignTemplate.All.Single(t => t.Id == id && t.Version == version);

    [Fact]
    public void B_v2_is_B_v1_with_every_word_kept_and_the_Site_line_its_only_link()
    {
        string[] v1 = Template("B", "v1").Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        string v2 = Template("B", "v2").Text.Replace("\r\n", "\n", StringComparison.Ordinal);

        Assert.Equal(string.Join("\n", v1.Where(line => !line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("- Site: ", StringComparison.Ordinal))), v2);
        Assert.EndsWith("Steve\n\n**Links**\n- Site: {SiteLink}\n", v2, StringComparison.Ordinal);
        Assert.Equal(["{SiteLink}"], Regex.Matches(v2, @"\{\w+Link\}").Select(m => m.Value));
        Assert.Equal(("B", "v2"), (CampaignTemplate.For('B').Id, CampaignTemplate.For('B').Version));
    }

    [Theory]
    [InlineData("A", "v2")]
    [InlineData("A", "v3")]
    [InlineData("B", "v2")]
    [InlineData("P", "v1")]
    [InlineData("P", "v2")]
    public void Every_current_campaign_email_carries_one_link_and_no_attachment(string id, string version)
    {
        var lead = CampaignSendTests.Lead(id == "B" ? 'B' : 'A', edit: b => b.SiteLink = "https://theyard.stevenstout.biz/?view=review&r=abc123");
        var email = TemplateRender.Render(Template(id, version), TemplateRender.Values(lead, Eight), TemplateRender.Optional);
        Assert.True(email.Complete, string.Join(", ", email.Blanks));

        Assert.Single(Regex.Matches(email.Text!, "https?://"));
        Assert.Single(Regex.Matches(email.Html!, "href=\""));
        Assert.Contains("?view=review&r=abc123", email.Text, StringComparison.Ordinal);

        // The message as the send builds it: one multipart/alternative, a plain part and an HTML part, nothing attached.
        string mime = GmailSender.Mime(new OutgoingMail("pat@acmedental.com", email.Subject!, email.Text!, email.Html!), "b1");
        Assert.Contains("Content-Type: multipart/alternative; boundary=\"b1\"", mime, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(mime, "^Content-Type: ", RegexOptions.Multiline).Count - 1);
        Assert.DoesNotContain("multipart/mixed", mime, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Content-Disposition", mime, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("application/pdf", mime, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_outgoing_mail_has_no_place_for_an_attachment()
    {
        Assert.Equal(["Cold", "Html", "InReplyTo", "Subject", "Text", "ThreadId", "To"], typeof(OutgoingMail).GetProperties().Select(p => p.Name).Where(n => n != "EqualityContract").Order(StringComparer.Ordinal));
    }
}
