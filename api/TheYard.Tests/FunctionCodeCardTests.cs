using System.Text.Json;
using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// funcdeploywatch1130: the watch's W19 reaches the nightly card through the Function's health route as one sentence
/// with both commits, on the health route's own section; any part out of its shape keeps the whole line off the card.
/// Fakes only (RULE 79): the route's answer is a string, the fold an empty one.
/// </summary>
public sealed class FunctionCodeCardTests
{
    private const string Main = "88567ec6188eb733960457718866bf77838f3862";

    private static string? Code(string fields)
    {
        using var answer = JsonDocument.Parse($$"""{"waiting":0,"function_code":{{fields}}}""");
        return FunctionHealth.From(answer.RootElement).Code;
    }

    [Fact]
    public void An_equal_reading_names_both_commits_and_says_equal()
    {
        Assert.Equal("the Function on 88567ec, main's functions code 88567ec: equal (W19 pass, read 02:43 Central)",
            Code($$"""{"word":"pass","running":"{{Main}}","main":"{{Main}}","read":"2026-12-01 02:43"}"""));
        Assert.Equal("the Function on 3351e0c, main's functions code 0223389 (W19 FAIL, read 10:12 Central)",
            Code("""{"word":"FAIL","running":"3351e0c7547066702263d40c90264281d093c8d8","main":"0223389fd5a48e82dacf79c59de61c23b2f35e2e","read":"2026-11-30 10:12"}"""));
    }

    [Fact]
    public void A_part_out_of_its_shape_or_no_reading_keeps_the_line_off()
    {
        Assert.Null(Code($$"""{"word":"pass","running":"<script>","main":"{{Main}}","read":"2026-12-01 02:43"}"""));
        Assert.Null(Code($$"""{"word":"maybe","running":"{{Main}}","main":"{{Main}}","read":"2026-12-01 02:43"}"""));
        Assert.Null(Code($$"""{"word":"pass","running":"{{Main}}","main":"{{Main}}","read":"today"}"""));
        using var none = JsonDocument.Parse("""{"waiting":0,"function_code":null}""");
        Assert.Null(FunctionHealth.From(none.RootElement).Code);
    }

    [Fact]
    public void The_health_routes_section_shows_its_code_and_not_read_without_it()
    {
        var noon = new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);
        var fold = new ProcessFold(true, null, [], new Dictionary<string, ProcessRun>());
        string sentence = "the Function on 88567ec, main's functions code 88567ec: equal (W19 pass, read 11:58 Central)";

        var figure = ProcessSections.Build(fold, null, _ => "", _ => null, noon, sentence).Single(s => s.Key == "MergerHealth").Figures[1];
        Assert.Equal(("Its code", sentence), (figure.Label, figure.Text));
        Assert.Equal("not read", ProcessSections.Build(fold, null, _ => "", _ => null, noon).Single(s => s.Key == "MergerHealth").Figures[1].Text);
    }
}
