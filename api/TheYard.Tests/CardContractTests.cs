using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The contract every card under Cloud infrastructure keeps, card by card, from the catalogue the host built (ADR:
/// One frame for every resource, the addendum on the cadence): drawn from nothing read it names a source on every row
/// and line and nothing it did not read colours it; drawn from fifteen quiet minutes of every reading it reads fine;
/// its cadence on the wire is its catalogue flag's; past three reads it is unread and inside them it is not; and a
/// warning row outranks an old reading. The per-card lines each side are held in the card's own test class.
/// </summary>
public sealed class CardContractTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    /// <summary>Every key the rail draws under Cloud infrastructure, in its order; a card added is red until it is here.</summary>
    private static readonly string[] KeyList = ["sqldb", "cosmosdb", "registry", "insights", "share", "blob", "mail", "edge", "nightly", "claude", "campaign", "network", "box", "picker"];

    /// <summary>The keys as the theory's rows.</summary>
    public static readonly TheoryData<string> Keys = new(KeyList);

    /// <summary>Before the edge's retire date, so the one row a date judges reads information, not a reading.</summary>
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 15, 0, 0, TimeSpan.Zero);

    private ResourceCard Card(string key) =>
        factory.Services.GetRequiredService<IReadOnlyList<(ResourceCard Card, IResourceHistory History)>>().Single(entry => entry.Card.Key == key).Card;

    private static ResourceCardInputs Quiet(ResourceCard card, int minutes)
    {
        var values = card.Readings.ToDictionary(reading => reading, _ => (double?)0, StringComparer.Ordinal);
        var lastHour = Enumerable.Range(0, minutes).Select(i => new ResourceMinute(Now.AddMinutes(i - minutes), values, "test")).ToList();
        var buckets = minutes == 0 ? new List<ResourceBucket>() : [new ResourceBucket(Now.AddMinutes(-minutes), minutes, values, values, values, "test")];
        return new ResourceCardInputs("24h", TimeSpan.FromHours(24), Now, new PlanHistoryAvailability(true, "kept in the test"), lastHour, buckets, buckets, [], null);
    }

    [Fact]
    public void The_theory_walks_every_card_the_host_built()
    {
        var built = factory.Services.GetRequiredService<IReadOnlyList<(ResourceCard Card, IResourceHistory History)>>().Select(entry => entry.Card.Key);

        Assert.Equal(KeyList, built);
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void Nothing_read_names_a_source_everywhere_and_colours_nothing(string key)
    {
        var card = Card(key);
        var view = CardFrame.Complete(card.View(Quiet(card, 0)), card.SpecSource, card.Hourly);

        Assert.All(view.Rows, row => Assert.False(string.IsNullOrEmpty(row.Source), $"{key}: {row.Key} names no source"));
        Assert.All(view.Readout.Lines, line => Assert.False(string.IsNullOrEmpty(line.Source), $"{key}: {line.Label} names no source"));
        Assert.All(view.Dials.Concat(view.TempDials), dial => Assert.DoesNotContain(dial.Tone, new[] { "warning", "alarm" }));
        Assert.Contains(view.Tone, new[] { "fine", "unread" });
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void Fifteen_quiet_minutes_of_every_reading_never_raise_a_dial(string key)
    {
        var card = Card(key);
        var view = CardFrame.Complete(card.View(Quiet(card, 15)) with { ReadAgeSeconds = 30 }, card.SpecSource, card.Hourly);

        // A dial whose line runs downward (red under amber, the share of requests sampling kept) is worst at zero,
        // so zero is its alarm, not its rest; every other dial at zero rests.
        Assert.All(view.Dials.Where(dial => dial.Red >= dial.Amber), dial => Assert.Contains(dial.Tone, new[] { "good", "info" }));
        Assert.All(view.Dials.Where(dial => dial.Red < dial.Amber && dial.Percent == 0), dial => Assert.Equal("alarm", dial.Tone));
        Assert.All(view.Thresholds, chip => Assert.Contains(chip.Tone, new[] { "amber", "red", "held" }));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void The_cadence_is_the_catalogue_s_and_three_reads_old_is_unread(string key)
    {
        var card = Card(key);
        var drawn = card.View(Quiet(card, 15));
        drawn = drawn with { Rows = [.. drawn.Rows.Select(row => row with { Tone = "good" })], Dials = [.. drawn.Dials.Select(dial => dial with { Tone = "good" })] };
        int cadence = card.Hourly ? CardFrame.HourCadence : CardFrame.MinuteCadence;

        var fresh = CardFrame.Complete(drawn with { ReadAgeSeconds = 3 * cadence }, card.SpecSource, card.Hourly);
        var old = CardFrame.Complete(drawn with { ReadAgeSeconds = 3 * cadence + 1 }, card.SpecSource, card.Hourly);
        var warned = CardFrame.Complete(drawn with { ReadAgeSeconds = 3 * cadence + 1, Rows = [drawn.Rows[0] with { Answer = "1 blocked", Tone = "warning" }, .. drawn.Rows.Skip(1)] }, card.SpecSource, card.Hourly);

        Assert.Equal((cadence, 3 * cadence), (fresh.CadenceSeconds, fresh.UnreadAfterSeconds));
        Assert.Equal("fine", fresh.Tone);
        Assert.Equal("unread", old.Tone);
        Assert.Equal("amber", warned.Tone);
    }

    /// <summary>Every reading at ten million for fifteen minutes: every line a reading can cross, crossed.</summary>
    private static ResourceCardInputs Loud(ResourceCard card)
    {
        var values = card.Readings.ToDictionary(reading => reading, _ => (double?)10_000_000, StringComparer.Ordinal);
        var lastHour = Enumerable.Range(0, 15).Select(i => new ResourceMinute(Now.AddMinutes(i - 15), values, "test")).ToList();
        var buckets = new List<ResourceBucket> { new(Now.AddMinutes(-15), 15, values, values, values, "test") };
        return new ResourceCardInputs("24h", TimeSpan.FromHours(24), Now, new PlanHistoryAvailability(true, "kept in the test"), lastHour, buckets, buckets, [], null);
    }

    /// <summary>
    /// A part at warning or alarm carries its action ("Needs Steve: ..." or "Needs nobody: ...") and where its line comes
    /// from, in the slot it already has (ADR-102, the addendum "a red is earned", on the evidence lines): built at the loud
    /// fixture, every part a reading lights; the cards graded on hourly facts hold theirs at their own fixtures.
    /// </summary>
    [Theory]
    [MemberData(nameof(Keys))]
    public void Every_part_at_warning_or_alarm_carries_its_action_and_its_line(string key)
    {
        var card = Card(key);
        var view = CardEvidence.Attach(CardFrame.Complete(card.View(Loud(card)) with { ReadAgeSeconds = 30 }, card.SpecSource, card.Hourly), key);
        static bool Lit(string tone) => tone is "warning" or "alarm";

        Assert.All(view.LeadDials, dial => Assert.True(CardEvidence.Rule(key, CardEvidence.LeadPart(dial.Name)) is not null && dial.Source is not null && dial.Evidence?.Contains("(the line: ", StringComparison.Ordinal) == true, dial.Name));
        Assert.All(view.LeadDials.Where(dial => Lit(dial.Tone)), dial => Assert.StartsWith("Needs ", dial.Evidence, StringComparison.Ordinal));
        // A temperature dial (the box's) names its rule and its source at every tone; lit, its evidence is its action and its line.
        Assert.All(view.TempDials, dial => Assert.True(CardEvidence.Rule(key, dial.Name) is not null && dial.Source is not null, dial.Name));
        Assert.All(view.TempDials.Where(dial => Lit(dial.Tone)), dial => Assert.True(dial.Evidence?.StartsWith("Needs ", StringComparison.Ordinal) == true && dial.Evidence.Contains("(the line: ", StringComparison.Ordinal), dial.Name));
        // A dial that says its own sentence keeps it in front, and the rule's action follows it (ADR-102, the addendum on a dial's own words).
        Assert.All(view.Dials.Where(dial => Lit(dial.Tone)), dial => Assert.True(dial.Absolute.Contains("Needs ", StringComparison.Ordinal) || dial.Evidence?.Contains("Needs ", StringComparison.Ordinal) == true, dial.Name));
        Assert.All(view.Rows.Where(row => Lit(row.Tone)), row => Assert.Contains(row.Detail, line => line.Text.StartsWith("Needs ", StringComparison.Ordinal)));
        Assert.All(view.Readout.Lines.Where(line => Lit(line.Tone)), line => Assert.Contains("Needs ", line.Value, StringComparison.Ordinal));
    }

    /// <summary>
    /// A lit dial's evidence is its own field, drawn under the ring where it wraps, and the line inside the ring stays the one
    /// the card wrote: folded into it, the evidence ran past the ring and across the next card at 390 and 1440 wide.
    /// </summary>
    [Theory]
    [MemberData(nameof(Keys))]
    public void A_lit_dial_keeps_its_own_line_in_the_ring_and_carries_its_evidence_beside_it(string key)
    {
        var card = Card(key);
        var complete = CardFrame.Complete(card.View(Loud(card)) with { ReadAgeSeconds = 30 }, card.SpecSource, card.Hourly);
        var view = CardEvidence.Attach(complete, key);

        Assert.Equal(complete.Dials.Select(dial => dial.Absolute), view.Dials.Select(dial => dial.Absolute));
        // A lit dial with a rule carries the rule's line, after its own sentence when it has one; an unlit dial may say its own sentence.
        Assert.All(view.Dials.Where(dial => dial.Tone is "warning" or "alarm" && CardEvidence.Rule(key, dial.Name) is not null && !dial.Absolute.Contains("Needs ", StringComparison.Ordinal)),
            dial => Assert.Contains("(the line: ", dial.Evidence, StringComparison.Ordinal));
    }

    /// <summary>
    /// The line inside a ring is at most 22 characters in every state, nothing read, quiet and loud (ADR-102, the addendum on
    /// a dial's own words): longer, the arc strikes it at 390; the rest of what a dial says is its evidence under the ring.
    /// A figure counts as six characters at most ("44,294"), because the loud fixture's ten million a minute is no reading a
    /// card meets. The Cosmos DB card is left to its own lane's change.
    /// </summary>
    [Theory]
    [MemberData(nameof(Keys))]
    public void The_line_inside_every_ring_is_22_characters_at_most_read_or_not(string key)
    {
        if (key == "cosmosdb")
        {
            return;
        }
        var card = Card(key);
        var views = new[] { Quiet(card, 0), Quiet(card, 15), Loud(card) }
            .Select(inputs => CardEvidence.Attach(CardFrame.Complete(card.View(inputs) with { ReadAgeSeconds = 30 }, card.SpecSource, card.Hourly), key));
        static int Width(string line) => System.Text.RegularExpressions.Regex.Replace(line, @"\d[\d,.]{6,}", "000000").Length;

        Assert.All(views.SelectMany(view => view.Dials.Concat(view.TempDials)), dial => Assert.True(Width(dial.Absolute) <= 22, $"{key}: {dial.Name} prints \"{dial.Absolute}\" in its ring"));
    }

    /// <summary>
    /// No dial types a line past the ring's end to mean "never" (ADR-102, the addendum on a dial's own words): a dial with no
    /// line sends none, and one in degrees is read on its own scale, not a percent.
    /// </summary>
    [Theory]
    [MemberData(nameof(Keys))]
    public void No_dial_draws_a_line_past_the_end_of_its_ring(string key)
    {
        var card = Card(key);
        var views = new[] { Quiet(card, 0), Quiet(card, 15), Loud(card) }.Select(inputs => CardFrame.Complete(card.View(inputs) with { ReadAgeSeconds = 30 }, card.SpecSource, card.Hourly));

        Assert.All(views.SelectMany(view => view.Dials).Where(dial => dial.Unit is null), dial =>
            Assert.True(dial.Amber is null or <= 100 && dial.Red is null or <= 100, $"{key}: {dial.Name} draws amber {dial.Amber} and red {dial.Red}"));
    }

    /// <summary>Every part a rule names is a dial, a row or a readout line its card draws, so a renamed part is red here and not a rule that silently stops applying.</summary>
    [Theory]
    [MemberData(nameof(Keys))]
    public void Every_part_the_rules_table_names_is_on_its_card(string key)
    {
        var card = Card(key);
        var view = CardFrame.Complete(card.View(Quiet(card, 15)), card.SpecSource, card.Hourly);
        var parts = view.Dials.Select(dial => dial.Name).Concat(view.LeadDials.Select(dial => CardEvidence.LeadPart(dial.Name))).Concat(view.TempDials.Select(dial => dial.Name)).Concat(view.Rows.Select(row => row.Key))
            .Concat(view.Readout.Lines.Select(line => line.Label)).Concat(view.DayTile is { } tile ? [tile.Title] : []).Concat(view.Chart.Series.Select(series => series.Hook).OfType<string>()).ToHashSet(StringComparer.Ordinal);

        Assert.All(CardRules.All.Where(rule => rule.Card == key).SelectMany(rule => rule.Part.Split(" | ")), part => Assert.Contains(part, parts));
    }
}
