using System.Text.Json;
using TheYard.Api.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// The gate's four files as the factory reads them, and the board's windows and Central days (ADR: The software
/// factory is a page of its own): a review row is a shipped version only with a version and a time, the test record's
/// newest run adds its suites, a stop is one per run id from either file, a listed version needs a version and a
/// plain title, the week and the month and all of it count by Central's calendar, and the newest listed version leads
/// the home strip. Every name and number is made up.
/// </summary>
public sealed class FactoryLedgerTests
{
    /// <summary>Tuesday 29 December 2026, 2:58 PM Central.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 20, 58, 0, TimeSpan.Zero);

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    private static IReadOnlyList<FactoryShip> Ships(string findings, string? tests = null) =>
        FactoryLedgerFile.Parse(Json(findings), tests is null ? null : Json(tests), null, null).Ships;

    [Theory]
    [InlineData("full", FactoryReview.Reviewed)]
    [InlineData("rate limited", FactoryReview.RateLimited)]
    [InlineData("rate limited, retried", FactoryReview.RateLimited)]
    [InlineData("timed out", FactoryReview.NotReviewed)]
    [InlineData("", FactoryReview.NotReviewed)]
    [InlineData(null, FactoryReview.NotReviewed)]
    public void A_review_row_is_worded_by_what_it_says(string? reviewed, FactoryReview review) =>
        Assert.Equal(review, FactoryLedgerFile.ReviewOf(reviewed));

    [Fact]
    public void A_review_row_without_a_version_or_a_time_is_not_a_ship()
    {
        var ships = Ships("""
            {"rows":[
              {"version":"9.0.0.1","at":"2026-12-29T15:00:00Z","reviewed":"full"},
              {"version":"9.0.0","at":"2026-12-29T15:00:00Z","reviewed":"full"},
              {"at":"2026-12-29T15:00:00Z","reviewed":"full"},
              {"version":"9.0.0.2","reviewed":"full"},
              {"version":"9.0.0.3","at":"not a time","reviewed":"full"},
              {"version":9,"at":"2026-12-29T15:00:00Z"}
            ]}
            """);
        Assert.Equal(["9.0.0.1"], ships.Select(ship => ship.Version));
        Assert.Equal((FactoryReview.Reviewed, (int?)null, (int?)null), (ships[0].Review, ships[0].Tests, ships[0].LiveSeconds));
    }

    [Fact]
    public void A_version_reviewed_twice_keeps_its_last_row()
    {
        var ships = Ships("""
            {"rows":[
              {"version":"9.0.0.1","at":"2026-12-29T15:00:00Z","reviewed":"timed out"},
              {"version":"9.0.0.1","at":"2026-12-29T16:00:00Z","reviewed":"full"}
            ]}
            """);
        Assert.Equal(FactoryReview.Reviewed, ships.Single().Review);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 16, 0, 0, TimeSpan.Zero), ships.Single().LandedAt);
    }

    [Fact]
    public void The_test_record_sets_the_landing_time_the_count_the_lines_and_the_time_to_live()
    {
        var ships = Ships(
            """{"rows":[{"version":"9.0.0.1","at":"2026-12-29T15:00:00Z","reviewed":"full"},{"version":"9.0.0.2","at":"2026-12-29T17:00:00Z","reviewed":"full"}]}""",
            """
            {"version":"9.0.0.2","ranAt":"2026-12-29T17:05:00Z","changedLines":40,
             "suites":[{"passed":100},{"passed":20},{"name":"no count"}],
             "history":[
               {"version":"9.0.0.1","ranAt":"2026-12-29T15:10:00Z","passed":118,"changedLines":12,"liveSeconds":700},
               {"version":"9.0.0.2","ranAt":"2026-12-29T17:01:00Z","passed":1,"liveSeconds":650}
             ]}
            """);
        var older = ships.Single(ship => ship.Version == "9.0.0.1");
        var newest = ships.Single(ship => ship.Version == "9.0.0.2");
        Assert.Equal((118, 12, 700), (older.Tests!.Value, older.Lines!.Value, older.LiveSeconds!.Value));
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 15, 10, 0, TimeSpan.Zero), older.LandedAt);
        Assert.Equal((120, 40, 650), (newest.Tests!.Value, newest.Lines!.Value, newest.LiveSeconds!.Value));
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 17, 5, 0, TimeSpan.Zero), newest.LandedAt);
    }

    [Fact]
    public void A_newest_run_with_no_suites_keeps_the_count_its_history_row_had()
    {
        var ships = Ships(
            """{"rows":[{"version":"9.0.0.2","at":"2026-12-29T17:00:00Z","reviewed":"full"}]}""",
            """{"version":"9.0.0.2","history":[{"version":"9.0.0.2","ranAt":"2026-12-29T17:01:00Z","passed":77,"changedLines":5}]}""");
        Assert.Equal((77, 5), (ships.Single().Tests!.Value, ships.Single().Lines!.Value));
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 17, 1, 0, TimeSpan.Zero), ships.Single().LandedAt);
    }

    [Fact]
    public void A_stop_is_one_per_run_from_either_file_and_keeps_only_its_job_names()
    {
        var (_, reds, _) = FactoryLedgerFile.Parse(null,
            Json("""{"reds":[{"run":11,"at":"2026-12-29T12:00:00Z","failed":["dotnet"]},{"run":12,"at":"2026-12-29T12:30:00Z"}]}"""),
            Json("""
                {"rows":[
                  {"run":11,"at":"2026-12-29T12:00:00Z","failed":["browser 1 of 2", 4, null],"branch":"ready/example1230-abcdef12"},
                  {"run":"13","at":"2026-12-29T13:00:00Z"},
                  {"run":14},
                  "not a row",
                  {"run":15,"at":"2026-12-29T14:00:00Z","failed":"dotnet"}
                ]}
                """),
            null);
        Assert.Equal([11L, 15L, 12L], reds.Select(red => red.Run));
        Assert.Equal(["browser 1 of 2"], reds[0].Failed);
        Assert.Empty(reds[1].Failed);
        Assert.DoesNotContain("example1230", JsonSerializer.Serialize(reds), StringComparison.Ordinal);
    }

    [Fact]
    public void A_listed_version_needs_a_version_and_a_plain_title_and_keeps_its_figure()
    {
        var (_, _, seeds) = FactoryLedgerFile.Parse(null, null, null, Json("""
            {"versions":[
              {"version":"9.0.0.1","title":"Example faster page","area":"speed","note":"It loads faster.","commit":"abcdef1","metric":{"unit":"bytes","before":2000,"after":1500}},
              {"version":"9.0.0.2","title":"<b>not plain</b>"},
              {"version":"nine","title":"Example"},
              {"title":"No version"},
              {"version":"9.0.0.3","title":"Example half a figure","metric":{"unit":"bytes","before":2000,"after":"1500"}},
              {"version":"9.0.0.4","title":"Example strange area","area":"payroll","note":"<x>"}
            ]}
            """));
        Assert.Equal(["9.0.0.1", "9.0.0.3", "9.0.0.4"], seeds.Select(seed => seed.Version));
        Assert.Equal(new FactorySeed("9.0.0.1", "abcdef1", "Example faster page", "Speed", "It loads faster.", new FactoryMetric("bytes", 2000, 1500)), seeds[0]);
        Assert.Null(seeds[1].Metric);
        Assert.Equal(("Other", (string?)null), (seeds[2].Area, seeds[2].Note));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("{\"rows\":{}}")]
    [InlineData("{\"rows\":null}")]
    public void A_file_of_the_wrong_shape_reads_as_empty(string text)
    {
        var (ships, reds, seeds) = FactoryLedgerFile.Parse(Json(text), Json(text), Json(text), Json(text));
        Assert.Empty(ships);
        Assert.Empty(reds);
        Assert.Empty(seeds);
    }

    [Fact]
    public void The_data_folder_reads_its_files_and_a_missing_or_broken_one_as_empty()
    {
        string folder = Directory.CreateTempSubdirectory("factory-ledger-").FullName;
        try
        {
            Assert.Empty(new FactoryLedgerFile(folder).Read().Ships);
            File.WriteAllText(Path.Combine(folder, "coderabbit-findings.json"), """{"rows":[{"version":"9.0.0.1","at":"2026-12-29T15:00:00Z","reviewed":"full"}]}""");
            File.WriteAllText(Path.Combine(folder, "gate-reds.json"), "{ not json");
            var (ships, reds, seeds) = new FactoryLedgerFile(folder).Read();
            Assert.Equal(["9.0.0.1"], ships.Select(ship => ship.Version));
            Assert.Empty(reds);
            Assert.Empty(seeds);
            Assert.Equal(4, FactoryLedgerFile.Files.Count);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void The_checked_in_list_reads_and_names_no_lane()
    {
        string data = Path.Combine(Repo.Root(), "data");
        var (_, _, seeds) = new FactoryLedgerFile(data).Read();
        Assert.NotEmpty(seeds);
        Assert.All(seeds, seed => Assert.True(FactoryRules.IsVersion(seed.Version)));
        Assert.All(seeds, seed => Assert.Contains(seed.Area, FactoryRules.Areas));
        Assert.Equal(seeds.Count, seeds.Select(seed => seed.Version).Distinct().Count());
    }

    private static DateTimeOffset Central(int month, int day, int hour) => new(2026, month, day, hour, 0, 0, TimeSpan.FromHours(-6));

    private static FactoryInput Spread() => new(null, [],
        [
            new("9.0.0.5", Central(12, 29, 9), FactoryReview.Reviewed, null, null, null),
            new("9.0.0.4", Central(12, 23, 9), FactoryReview.Reviewed, 400, null, null),
            new("9.0.0.3", Central(12, 22, 23), FactoryReview.Reviewed, 300, null, null),
            new("9.0.0.2", Central(12, 1, 9), FactoryReview.Reviewed, 200, null, null),
            new("9.0.0.1", Central(6, 1, 9), FactoryReview.Reviewed, 100, null, null),
        ],
        [new(1, Central(12, 29, 8), ["dotnet"]), new(2, Central(12, 20, 8), ["dotnet"])],
        [new("9.0.0.1", null, "Example first", "Docs", null, null), new("9.0.0.3", null, "Example third", "Docs", null, null)]);

    [Theory]
    [InlineData("7d", 2, 2)]
    [InlineData("30d", 4, 4)]
    [InlineData("all", 5, 5)]
    [InlineData("forever", 2, 2)]
    public void A_window_counts_the_versions_and_the_days_of_its_central_calendar(string window, int versions, int days)
    {
        var view = FactoryBoard.Build(Spread(), window, Now);
        Assert.Equal(versions, view.Versions);
        Assert.Equal(days, view.Days.Count(day => day.Shipped > 0));
    }

    [Fact]
    public void The_figures_count_the_week_and_the_newest_count_even_in_a_longer_window()
    {
        var view = FactoryBoard.Build(Spread(), "all", Now);
        Assert.Equal(new FactoryFigures(1, 2, 400, 1), view.Figures);
        Assert.Equal(["9.0.0.3", "9.0.0.1"], view.Cards.Select(card => card.Version));
        Assert.Equal("9.0.0.3", view.LastListed!.Version);
        Assert.Equal(["9.0.0.3"], FactoryBoard.Build(Spread(), "30d", Now).Cards.Select(card => card.Version));
        Assert.Equal("9.0.0.3", FactoryBoard.Build(Spread(), "7d", Now).LastListed!.Version);
        Assert.Empty(FactoryBoard.Build(Spread(), "7d", Now).Cards);
    }

    [Fact]
    public void A_late_evening_landing_counts_in_its_central_day_not_its_utc_one()
    {
        var day = FactoryBoard.Build(Spread(), "all", Now).Days.Single(each => each.Date == "2026-12-22");
        Assert.Equal(("Tuesday 22 December", 1, 0), (day.Label, day.Shipped, day.Unlisted));
        Assert.Equal(new DateOnly(2026, 12, 22), FactoryBoard.DayOf(Central(12, 22, 23)));
    }

    [Fact]
    public void A_day_with_only_a_stop_has_a_card_that_counts_it()
    {
        var day = FactoryBoard.Build(Spread(), "30d", Now).Days.Single(each => each.Date == "2026-12-20");
        Assert.Equal((0, 0, 1, 1), (day.Shipped, day.Rows.Count, day.StoppedUnlisted, day.Stopped));
    }

    [Fact]
    public void A_lane_kept_before_the_version_list_lists_its_one_version_and_the_checked_in_list_keeps_the_earlier()
    {
        var lane = new FactoryLane("abcdef", "Example lane title", "Design", null, null, FactoryRules.Live, null, Central(12, 29, 7), Central(12, 29, 10),
            null, null, 1, "9.0.0.5", null, [], Now);
        var input = Spread() with { Lanes = [lane], Seeds = [] };
        Assert.Equal(["9.0.0.5"], FactoryBoard.Build(input, "all", Now).Cards.Select(card => card.Version));
        var listed = input with { Seeds = [new("9.0.0.4", null, "Example lane title", "Design", null, null)] };
        Assert.Equal(["9.0.0.5", "9.0.0.4"], FactoryBoard.Build(listed, "all", Now).Cards.Select(card => card.Version));
        Assert.Equal(["abcdef", "9.0.0.4"], FactoryBoard.Build(listed, "all", Now).Cards.Select(card => card.Key));
    }

    [Fact]
    public void A_lane_that_names_a_listed_version_gives_its_own_words_and_keeps_the_lists_figure()
    {
        var lane = new FactoryLane("abcdef", "Example lane title", "Search", null, "Claude Opus 5.5", FactoryRules.Live, null, Central(12, 29, 7), Central(12, 29, 10),
            6, 6, 2, "9.0.0.5", null, [], Now);
        var input = Spread() with { Lanes = [lane], Seeds = [new("9.0.0.5", "abcdef1", "Example seed title", "Docs", "Seed note.", new FactoryMetric("bytes", 9, 8))] };
        var entry = FactoryBoard.Lane(input, "abcdef", Now)!;
        Assert.Equal(("Example lane title", "Search", "Seed note.", "abcdef1"), (entry.Title, entry.Area, entry.Note, entry.Commit));
        Assert.Equal((new FactoryMetric("bytes", 9, 8), 2, FactoryRules.Live), (entry.Metric!, entry.Attempt, entry.State));
        Assert.Equal("abcdef", FactoryBoard.Build(input, "7d", Now).Cards.Single().Key);
        Assert.Null(FactoryBoard.Lane(input, "", Now));
        Assert.Null(FactoryBoard.Lane(input, null, Now));
    }
}
