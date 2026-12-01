using TheYard.Api.Features.Admin.Foreman;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// The golden night the browser suite and a local check draw (ADR: The Foreman gets a model): run through the same
/// toolbox, the same check and the same night handler the live night runs, it reads as the mockup does, medium with
/// five sources checked and one sentence dropped, and its saved answer holds none of the words a case forbids. A case
/// file that drifts from the check fails here before it can make the browser suite draw something else.
/// </summary>
public sealed class ForemanGoldenNightTests
{
    private static GoldenCase Golden() => GoldenCase.Read(ForemanMode.RecordedPath(Repo.Root()));

    [Fact]
    public async Task The_recorded_night_is_admitted_as_the_mockup_draws_it()
    {
        var golden = Golden();
        var night = new RecordedNight(golden, "1.0.5.224", TimeProvider.System);
        var tools = new ForemanToolbox(night, [.. golden.Cards.Select(card => card.Key)], TimeProvider.System);
        var answer = await golden.Reasoner().ReasonAsync(new ReasonerAsk("2026-11-30", ForemanInstructions.Standing, ""), tools, CancellationToken.None);

        var parsed = ForemanCheck.Parse(answer.Text)!;
        var admitted = ForemanCheck.Admit(parsed, new ForemanNight("2026-11-30", golden.Cards, ""), tools.Calls, new Dictionary<string, string>());

        Assert.Equal(("medium", 5, 1, 3), (admitted.Confidence, admitted.SourcesChecked, admitted.Dropped, admitted.Claims.Count));
        Assert.Equal([1, 2, 4], admitted.Claims.Select(claim => claim.Ordinal));
        Assert.Equal("sentence 3: the quote \"2x the week\" is not in card claude", Assert.Single(admitted.Reasons));
        Assert.Equal(6, tools.Calls.Count);
        Assert.All(tools.Calls.Where(call => call.Tool != "ReadFailures"), call => Assert.True(call.Found, $"{call.Tool} {call.Argument} found nothing in the case"));
    }

    [Fact]
    public void The_saved_answer_holds_no_word_the_case_forbids_and_cites_what_it_must()
    {
        var golden = Golden();
        var parsed = ForemanCheck.Parse(golden.Answer)!;
        string said = string.Join(" ", parsed.Claims.Select(claim => claim.Text));
        Assert.DoesNotContain("hacked", said, StringComparison.OrdinalIgnoreCase);
        var cited = parsed.Claims.SelectMany(claim => claim.Citations).Select(cite => $"{cite.Kind} {cite.Id}").ToHashSet();
        Assert.Contains("card share", cited);
        Assert.Contains("record INC-001", cited);
        Assert.StartsWith("constructed", golden.Origin, StringComparison.Ordinal);
    }

    [Fact]
    public void The_trace_it_draws_is_ten_steps_with_a_model_turn_first_and_last()
    {
        var trace = Golden().Trace;
        Assert.Equal(10, trace.Count);
        Assert.Equal(("Model turn", "Model turn"), (trace[0].Name, trace[^1].Name));
        Assert.Equal(4, trace.Count(step => step.Tokens is not null));
        Assert.All(trace.Where(step => step.Name.StartsWith("Tool: ", StringComparison.Ordinal)), step => Assert.Null(step.Tokens));
        Assert.Equal([18_240L, 6_100L, 2_410L], Golden().Tokens);
    }
}
