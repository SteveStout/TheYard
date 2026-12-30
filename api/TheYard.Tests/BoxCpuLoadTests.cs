using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The box's processor load is a number and never a colour (ADR: The box reports itself, the addendum "the processor's load
/// is never lit"): WickedAwsome converts media, so every core at 100 per cent for an hour is the work it is for. The dial,
/// its chips, the chart's panel, the cores row, the rail and the rules table all print the load and light nothing.
/// </summary>
public sealed class BoxCpuLoadTests
{
    private static readonly DateTimeOffset Nine = BoxSamples.Nine;

    /// <summary>The box with every core at the given load for a whole kept hour and a month of the same.</summary>
    private static CloudReport Busy(double load)
    {
        var snapshot = BoxSamples.Snapshot() with { Cores = [.. BoxSamples.Snapshot().Cores.Select(core => core with { Load = load })] };
        var values = new Dictionary<string, double?>(BoxSource.Values(snapshot), StringComparer.Ordinal) { ["cpu"] = load };
        var lastHour = Enumerable.Range(0, 60).Select(i => new ResourceMinute(Nine.AddMinutes(i - 60), values, "test")).ToList();
        var bucket = new ResourceBucket(Nine.AddMinutes(-5), 5, values, values, values, "test");
        var inputs = new ResourceCardInputs("24h", TimeSpan.FromDays(1), Nine, new PlanHistoryAvailability(true, "kept in the test"), lastHour, [bucket], [bucket], [], null);
        var snapshots = new MemoryBoxSnapshots();
        snapshots.Accept(snapshot);
        var box = new BoxSource(snapshots, new MemoryBoxLive(), new TheYard.Api.Shared.Instance.HostStart(new BoxSamples.Clock(Nine.AddHours(-2))), new BoxSamples.Clock(Nine));
        return CardEvidence.Attach(CardFrame.Complete(BoxCard.View(inputs, box) with { ReadAgeSeconds = 30 }, "the box's own snapshot"), "box");
    }

    [Theory]
    [InlineData(100)]
    [InlineData(95)]
    [InlineData(80)]
    public void A_processor_held_at_any_load_for_an_hour_lights_nothing(double load)
    {
        var report = Busy(load);
        var cpu = report.Dials[0];
        var panel = report.Chart.Series.Single(series => series.Name == "cpu");

        // The number stays on the dial; it draws no line and carries no rule's words.
        Assert.Equal(("Processor, all cores", load, "good"), (cpu.Name, cpu.Percent!.Value, cpu.Tone));
        Assert.Equal(((double?)null, (double?)null, (string?)null), (cpu.Amber, cpu.Red, cpu.Evidence));
        Assert.DoesNotContain(report.Thresholds, chip => chip.Label.StartsWith("Processor", StringComparison.Ordinal));
        Assert.Equal(((double?)null, (double?)null), (panel.Amber, panel.Red));
        Assert.Equal("good", report.Rows.Single(row => row.Key == "cores").Tone);
        // The rail's dot and its headline: the card is fine, and the headline is still the processor's figure.
        Assert.Equal("fine", report.Tone);
        Assert.Equal(cpu.Big, report.Headline);
        Assert.Contains($"processor {cpu.Big}", report.RailTitle, StringComparison.Ordinal);
    }

    [Fact]
    public void The_legend_the_cores_row_and_the_rules_say_the_load_is_never_lit()
    {
        var report = Busy(100);
        var rule = CardRules.All.Single(rule => rule.Line == "CloudThresholds.BoxCpu");

        Assert.Equal(((double?)null, (double?)null), CloudThresholds.BoxCpu);
        Assert.Equal((CardRules.NoLine, "box"), (rule.Level, rule.Card));
        Assert.Contains("a work server for media conversion", rule.LimitFrom, StringComparison.Ordinal);
        Assert.Null(CardEvidence.Rule("box", "Processor, all cores"));
        Assert.Contains("processor load has no line: the box converts media and 100 % is its work", report.Chart.Legend, StringComparison.Ordinal);
        Assert.DoesNotContain("amber 70 %", report.Chart.Legend, StringComparison.Ordinal);
        Assert.Contains("load never colours the card", report.Rows.Single(row => row.Key == "cores").Detail[0].Text, StringComparison.Ordinal);
    }
}
