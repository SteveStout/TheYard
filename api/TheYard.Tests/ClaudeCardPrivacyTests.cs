using System.Text.Json;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The Claude usage card names no dispatch lane (ADR: A lane is private until it is marked public): the
/// dispatcher posts each run with the lane's name as its mode, so the card's source reads every dispatch
/// document back with its mode as "not listed", and nothing the card sends at any window carries the name.
/// The names here are made up.
/// </summary>
public sealed class ClaudeCardPrivacyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 18, 0, 0, TimeSpan.Zero);

    private static UsageRecord Doc(string lane, string? mode, int minutesAgo, string run) =>
        new(lane, UsageKind.Plan, "claude-opus-5-5", 40, 1_000, 90_000, 4_000, 120_000, 0.91m, run, "11:30", mode, Now.AddMinutes(-minutesAgo));

    private static readonly UsageRecord[] Docs =
    [
        Doc(ClaudeSource.DispatchLane, "examplecoapply", 5, "aba88882-0000-4000-8000-000000000001"),
        Doc(ClaudeSource.DispatchLane, "replydraft-exampleco-dry", 50, "aba88882-0000-4000-8000-000000000002"),
        Doc(ClaudeCard.NightlyLane, "bookkeeping", 90, "18745020001"),
    ];

    private static async Task<(ClaudeSource Source, ResourceCard Card, IReadOnlyList<ResourceMinute> Minutes)> Read()
    {
        var log = new MemoryUsageLog("kept in the test");
        foreach (var doc in Docs)
        {
            await log.UpsertAsync(doc, CancellationToken.None);
        }
        var source = new ClaudeSource(log, new FixedClock(Now));
        var azure = new AzureMetrics("client-1", configured: false);
        var site = new AzureResources("RG-TEST", "app-test", "sqldb-test", "cosmos-test", "log-test", "acs-test", "edge-test", new Uri("https://yard.example"), new DateOnly(2026, 12, 30));
        var cards = ResourceCatalog.Cards(azure, new ResourceDirectory(azure, "/subscriptions/sub-1/resourceGroups/RG-TEST", TimeProvider.System), new NetlifyEdge(null, "edge-test", new Uri("https://yard.example")), (3, "m1"), site, claude: source);
        var card = cards.Single(c => c.Key == "claude");
        return (source, card, await card.Minutes(Now.AddMinutes(-10), Now, "1.0.5.1", CancellationToken.None));
    }

    [Fact]
    public async Task A_dispatch_run_reads_back_not_listed_and_keeps_its_dry_mark()
    {
        var (source, _, _) = await Read();
        var dispatch = source.Records.Where(record => record.Lane == ClaudeSource.DispatchLane).ToList();
        Assert.Equal(2, dispatch.Count);
        Assert.All(dispatch, record => Assert.StartsWith(ClaudeSource.NotListed, record.Mode, StringComparison.Ordinal));
        Assert.Single(dispatch, record => record.Dry);
        Assert.Equal("not listed (dry run)", ClaudeRows.ModeWords(dispatch.Single(record => record.Dry)));
        // Another lane's mode is its own word, untouched.
        Assert.Equal("bookkeeping", source.Records.Single(record => record.Lane == ClaudeCard.NightlyLane).Mode);
    }

    [Theory]
    [InlineData("24h")]
    [InlineData("7d")]
    [InlineData("30d")]
    public async Task No_window_of_the_card_carries_a_dispatch_lane_name(string window)
    {
        var (_, card, minutes) = await Read();
        var length = window switch { "24h" => TimeSpan.FromDays(1), "7d" => TimeSpan.FromDays(7), _ => TimeSpan.FromDays(30) };
        var view = card.View(new ResourceCardInputs(window, length, Now, new PlanHistoryAvailability(true, "kept in the test"), minutes, [], [], [], null, "the test site"));
        string wire = JsonSerializer.Serialize(view);
        Assert.DoesNotContain("exampleco", wire, StringComparison.OrdinalIgnoreCase);
        var table = view.Rows.Single(row => row.Key == "runs").Table;
        Assert.Contains(table.Rows, row => row[2].Text == ClaudeSource.NotListed);
        Assert.Contains(table.Rows, row => row[2].Text == "bookkeeping");
    }

    [Fact]
    public void The_listing_rule_is_one_function_and_leaves_a_mode_less_run_alone()
    {
        var bare = Doc(ClaudeSource.DispatchLane, null, 1, "run-1");
        Assert.Equal(ClaudeSource.NotListed, ClaudeSource.Listed(bare).Mode);
        var other = Doc("Box chats", "chat", 1, "run-2");
        Assert.Same(other, ClaudeSource.Listed(other));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
