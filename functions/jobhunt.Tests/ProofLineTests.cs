using System.Text.RegularExpressions;
using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The fit-line templates' seventy-five words and their proof line (ADR-118, the addendum "the fit line gets the room it
/// needs, and the proof line follows the proof key"): A v6, A v7, P v5 and P v6 are A v4, A v5, P v3 and P v4 with the
/// check line's sentence chosen from a closed list by the lead's proof key, and the fit-line templates run to seventy-five
/// words where every other template keeps sixty. The two real rows below are Wheel's and Harvey's of 19 and 20 December,
/// whose phrases passed every guard and whose full line was turned down at sixty-three words; the people are made up.
/// </summary>
public sealed class ProofLineTests
{
    // 8:00 CDT on Saturday 24 October 2026, as CampaignSendTests reads it.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 10, 24);

    private const string Posting = "<p>We are hiring a Staff Software Engineer. You bring deep .NET experience and Azure in production, and some React.</p><ul><li>Team lead for four</li></ul>";

    private static LeadRecord Lead(string version, Action<LeadRecordBuilder>? edit = null) => CampaignSendTests.Lead('A', edit: b =>
    {
        b.SiteLink = "https://theyard.stevenstout.biz/?view=review&r=abc123";
        b.PostingUrl = "https://boards.example.com/acme/1";
        b.AskFor1 = ".NET";
        b.AskFor2 = "Azure";
        b.ProofKey = ProofKey.Platform;
        b.CreatedBy = version switch
        {
            "A-v7" => TrackAFeed.RunFor("leaders-20261024"),
            "P-v5" => PostedFeed.RunFor("server6am", emailFirst: true),
            "P-v6" => PostedFeed.RunFor("leaders-20261024", emailFirst: true),
            _ => TrackAFeed.RunFor(null),
        };
        if (version.StartsWith('P'))
        {
            b.AppliedAt = null;
        }
        edit?.Invoke(b);
    });

    private static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Check(LeadRecord lead, string? posting = Posting) =>
        CampaignCheck.Run(lead, [], [], [], Today, Eight, FollowUps.None, posting);

    [Theory]
    [InlineData("A-v6")]
    [InlineData("A-v7")]
    [InlineData("P-v5")]
    [InlineData("P-v6")]
    public void Each_new_version_is_the_one_the_send_picks(string version)
    {
        var template = CampaignTemplate.For(Lead(version));
        Assert.Equal(version, template.Id + "-" + template.Version);
    }

    [Theory]
    [InlineData("A-v4", "A-v6")]
    [InlineData("A-v5", "A-v7")]
    [InlineData("P-v3", "P-v5")]
    [InlineData("P-v4", "P-v6")]
    public void A_new_version_is_its_parent_with_the_check_line_s_sentence_made_the_proof_line(string parent, string child)
    {
        string old = CampaignTemplate.All.Single(t => t.Id + "-" + t.Version == parent).Text;
        string now = CampaignTemplate.All.Single(t => t.Id + "-" + t.Version == child).Text;
        Assert.Equal(old.Replace(FitLine.CheckLine, ProofLines.Slot, StringComparison.Ordinal), now);
    }

    [Theory]
    [InlineData("A-v6")]
    [InlineData("A-v7")]
    [InlineData("P-v5")]
    [InlineData("P-v6")]
    public void Each_new_version_renders_byte_for_byte_with_its_link_alone_and_no_dash_or_tell(string version)
    {
        var (verdict, email, _) = Check(Lead(version));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal(FitLineTests.Fixture(version + ".subject.txt").TrimEnd('\n'), email!.Subject);
        Assert.Equal(FitLineTests.Fixture(version + ".txt"), email.Text);
        Assert.Equal(FitLineTests.Fixture(version + ".html"), email.Html);
        Assert.True(email.FullFit);
        string[] paragraphs = email.Text!.TrimEnd('\n').Split("\n\n");
        Assert.Equal(ProofLines.Platform, paragraphs[3]);
        Assert.Equal("https://theyard.stevenstout.biz/?view=review&r=abc123", paragraphs[4]);
        Assert.InRange(EmailWords.Count(email.Text), 1, EmailWords.FitMax);
        Assert.Single(Regex.Matches(email.Text, "https://"));
        Assert.DoesNotContain('\u2014', email.Subject + email.Text + email.Html);
        Assert.Empty(Tells.Find(email.Subject + "\n" + email.Text));
    }

    [Theory]
    [InlineData("A-v1")]
    [InlineData("A-v2")]
    [InlineData("A-v3")]
    [InlineData("A-v4")]
    [InlineData("A-v5")]
    [InlineData("P-v3")]
    [InlineData("P-v4")]
    [InlineData("B-v1")]
    [InlineData("B-v2")]
    public void The_old_versions_still_render_byte_for_byte(string version)
    {
        var template = CampaignTemplate.All.Single(t => t.Id + "-" + t.Version == version);
        // The leads each old version's fixture was written from: CampaignSendTests' for A v1 to v3 and B, FitLineTests' for the four fit-line versions.
        var lead = version is "A-v1" or "A-v2" or "A-v3" ? CampaignSendTests.Lead('A') : version.StartsWith('B') ? CampaignSendTests.Lead('B') : Lead(version);
        string? fit = template.Text.Contains(FitLine.Slot, StringComparison.Ordinal) ? FitLine.Build(lead.AskFor1, lead.AskFor2, lead.ProofKey, Posting).Line : null;

        var email = TemplateRender.Render(template, TemplateRender.Values(lead, Eight, fit), TemplateRender.Optional);

        Assert.Equal(FitLineTests.Fixture(version + ".subject.txt").TrimEnd('\n'), email.Subject);
        Assert.Equal(FitLineTests.Fixture(version + ".txt"), email.Text);
        Assert.Equal(FitLineTests.Fixture(version + ".html"), email.Html);
    }

    [Theory]
    [InlineData(ProofKey.Ai, ProofLines.Ai)]
    [InlineData(ProofKey.Platform, ProofLines.Platform)]
    [InlineData(ProofKey.Reliability, ProofLines.Platform)]
    [InlineData(ProofKey.Leadership, ProofLines.Platform)]
    [InlineData(" Leadership ", ProofLines.Platform)]
    [InlineData(null, FitLine.CheckLine)]
    [InlineData("", FitLine.CheckLine)]
    [InlineData("speed", FitLine.CheckLine)]
    public void The_proof_key_chooses_the_proof_line_from_the_closed_list(string? key, string line)
    {
        Assert.Equal(line, ProofLines.For(key));
        var (verdict, email, _) = Check(Lead("A-v7", b => b.ProofKey = key));
        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal(line, email!.Text!.TrimEnd('\n').Split("\n\n")[3]);
    }

    [Fact]
    public void The_closed_list_holds_the_two_approved_texts_and_the_old_sentence_word_for_word()
    {
        Assert.Equal("Every version passes a test gate before it ships. Check my work in two minutes:", ProofLines.Ai);
        Assert.Equal("Two Azure data stores, one codebase, 150+ written decisions. Check my work in two minutes:", ProofLines.Platform);
        Assert.Equal("Built with AI, gated so quality never slides. Check my work in two minutes:", ProofLines.Default);
        Assert.Equal([ProofLines.Ai, ProofLines.Platform, ProofLines.Default], ProofLines.All);
    }

    [Fact]
    public void Every_line_on_the_closed_list_keeps_clear_of_the_held_words()
    {
        // The words that wait on Steve, spelled out of pieces so this file never carries one whole.
        string[] held = ["concur" + "rency", "serial" + "ization", "bid " + "handling", "ADR " + "110", "ADR " + "027", "ADR-" + "110", "ADR-" + "027", "Con" + "way", "Sto" + "ree"];
        foreach (string text in ProofLines.All.Concat(CampaignTemplate.All.Where(t => t.Text.Contains(ProofLines.Slot, StringComparison.Ordinal)).Select(t => t.Text)))
        {
            Assert.All(held, word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void The_fit_line_templates_run_to_seventy_five_words_and_every_other_template_keeps_sixty()
    {
        Assert.Equal(75, EmailWords.FitMax);
        Assert.Equal(60, EmailWords.Max);
        foreach (var template in CampaignTemplate.All)
        {
            // Template C carries no fit line and runs to seventy-five too: Steve's 20 December approval named it with the cap (AuditTemplateTests).
            Assert.Equal(template.Text.Contains(FitLine.Slot, StringComparison.Ordinal) || template.Id == CampaignTemplate.AuditId ? 75 : 60, EmailWords.MaxFor(template));
        }
    }

    [Theory]
    [InlineData("Senior Staff Software Engineer Platform")]
    [InlineData("Senior Staff Software Engineer, Platform and Data")]
    [InlineData("Senior Staff Principal Software Engineer, Platform and Data Systems")]
    public void A_full_line_between_sixty_one_and_seventy_five_words_renders_full(string title)
    {
        var (verdict, email, _) = Check(Lead("A-v7", b => { b.RoleTitle = title; b.AskFor1 = ".NET on Azure"; b.AskFor2 = "React"; }), Posting + " .NET on Azure");

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.InRange(EmailWords.Count(email!.Text!), 61, 75);
        Assert.True(email.FullFit);
        Assert.Contains(FitLine.Opening + ".NET on Azure and React, and I did both ", email.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_full_line_over_seventy_five_words_renders_the_fallback()
    {
        var lead = Lead("A-v7", b => b.RoleTitle = "Senior Staff Principal Software Engineer Lead Platform Reliability Data Systems Cloud");
        var (verdict, email, _) = Check(lead);

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.False(email!.FullFit);
        Assert.InRange(EmailWords.Count(email.Text!), 61, 75);
        Assert.Contains("\n\n" + FitLine.Fallback(ProofKey.Platform) + "\n\n", email.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_fallback_still_over_seventy_five_words_is_held_and_counted()
    {
        var lead = Lead("A-v7", b => b.RoleTitle = "Senior Staff Principal Software Engineer Lead Platform Reliability Data Systems Cloud Infrastructure and Developer Experience");
        var (verdict, email, block) = Check(lead);

        Assert.False(verdict.Allowed);
        Assert.StartsWith("over seventy-five words", verdict.Reason, StringComparison.Ordinal);
        Assert.Null(email);
        Assert.False(block);
    }

    [Theory]
    // The two rows the 60-word cap turned down: phrases, proof key and title as campaign.Leads held them at the send.
    [InlineData("Wheel", "Staff Software Engineer, AI-Native Systems", "architecture", "mentoring", null,
        "You will own the architecture of our AI-native systems and grow the team by mentoring engineers through code review.")]
    [InlineData("Harvey", "Engineering Manager, Product - SF", "React", "architecture", ProofKey.Leadership,
        "Our product is built in React and TypeScript; you will guide its architecture as the team grows.")]
    public void A_real_row_the_sixty_word_cap_turned_down_now_renders_full(string company, string title, string one, string two, string? key, string posting)
    {
        var lead = Lead("A-v7", b =>
        {
            b.CompanyName = company;
            b.RoleTitle = title;
            b.AskFor1 = one;
            b.AskFor2 = two;
            b.ProofKey = key;
        });
        var (verdict, email, _) = Check(lead, posting);

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.True(email!.FullFit);
        Assert.Contains($"{FitLine.Opening}{one} and {two}, and I did both ", email.Text, StringComparison.Ordinal);
        Assert.Equal(ProofLines.For(key), email.Text!.TrimEnd('\n').Split("\n\n")[3]);
        Assert.InRange(EmailWords.Count(email.Text), 61, EmailWords.FitMax);
    }
}
