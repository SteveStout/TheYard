using System.Text.Json;
using TheYard.Api.Features.Admin.Foreman;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// The three proofs (ADR: The Foreman gets a model): Hosted from Resource Manager's own answers, read once an hour;
/// Evaluated from the score and floor files; Monitored from the kept nights with its three tones; and the tiles drawn
/// only when all three read. Resource Manager is a hand-written fake, the files are written to a throwaway folder.
/// </summary>
public sealed class ForemanProofTests
{
    private const string Site = "dd34b0a6-4df7-4381-b6af-d1262a98f9ef";

    private const string Account = "/subscriptions/s/resourceGroups/g/providers/Microsoft.CognitiveServices/accounts/foundry-theyard-ss";

    private sealed class Arm(bool keyless = true, params string[] principals) : IAzureReads
    {
        public int Reads { get; private set; }

        public Task<JsonDocument> GetJsonAsync(string pathAndQuery, CancellationToken cancellation)
        {
            Reads++;
            string json = pathAndQuery.Contains("/roleAssignments", StringComparison.Ordinal)
                ? JsonSerializer.Serialize(new { value = principals.Select(id => new { properties = new { principalId = id, scope = Account } }).Append(new { properties = new { principalId = Site, scope = "/subscriptions/s/resourceGroups/g" } }) })
                : pathAndQuery.Contains("/deployments/", StringComparison.Ordinal)
                    ? """{"properties":{"model":{"name":"gpt-5-mini","version":"2025-08-07"}}}"""
                    : "{\"name\":\"foundry-theyard-ss\",\"properties\":{\"disableLocalAuth\":" + (keyless ? "true" : "false") + "}}";
            return Task.FromResult(JsonDocument.Parse(json));
        }
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Hosted_reads_the_model_the_account_and_the_sites_one_role_and_is_fine()
    {
        var arm = new Arm(true, Site, "a27f1c00-f587-4a3c-94b9-848b34cd9f5d");
        var clock = new Clock(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var hosted = new FoundryHosted(arm, Account, "foreman-mini", Site, clock);
        Assert.Equal(new ForemanHosted("gpt-5-mini", "foundry-theyard-ss", "foreman-mini", 1, "fine"), await hosted.HostedAsync(CancellationToken.None));
        await hosted.HostedAsync(CancellationToken.None);
        Assert.Equal(3, arm.Reads);
        clock.Now = clock.Now.AddMinutes(61);
        await hosted.HostedAsync(CancellationToken.None);
        Assert.Equal(6, arm.Reads);
    }

    [Theory]
    [InlineData(false, 1, "amber")]
    [InlineData(true, 0, "amber")]
    [InlineData(true, 2, "amber")]
    [InlineData(true, 1, "fine")]
    public async Task Hosted_is_amber_when_a_key_could_exist_or_the_site_holds_other_than_one_role(bool keyless, int siteRoles, string tone)
    {
        var hosted = new FoundryHosted(new Arm(keyless, [.. Enumerable.Repeat(Site, siteRoles)]), Account.ToUpperInvariant(), "foreman-mini", Site, TimeProvider.System);
        var read = await hosted.HostedAsync(CancellationToken.None);
        Assert.Equal((siteRoles, tone), (read!.SiteRoles, read.Tone));
    }

    [Fact]
    public void Evaluated_reads_the_score_and_the_newest_floor_and_is_red_under_it()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"theyard-score-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            Assert.Null(ScoreFiles.Read(folder));
            File.WriteAllText(Path.Combine(folder, "foreman-score.json"), JsonSerializer.Serialize(new ForemanScore(11, 12, [], "gpt-5-mini 2025-08-07", "foreman-mini", 41872, "https://github.com/SteveStout/TheYard/actions/runs/41872", "2026-12-01", "h"), ForemanNights.Json));
            File.WriteAllText(Path.Combine(folder, "foreman-floor.json"), JsonSerializer.Serialize(new ForemanFloor([new FloorStep("2026-12-01", 10, 12, 41872)]), ForemanNights.Json));
            Assert.Equal(new ForemanEvaluated(11, 12, 10, 41872, "https://github.com/SteveStout/TheYard/actions/runs/41872", "2026-12-01", "fine"), ScoreFiles.Read(folder));
            File.WriteAllText(Path.Combine(folder, "foreman-floor.json"), JsonSerializer.Serialize(new ForemanFloor([new FloorStep("2026-12-01", 10, 12, 1), new FloorStep("2026-12-02", 12, 12, 2)]), ForemanNights.Json));
            Assert.Equal("red", new ScoreFiles(folder).Evaluated()!.Tone);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ForemanRun Night(int day, string status, long tokensOut = 2_410, int month = 12) =>
        new(new DateOnly(2026, month, day), 1, status, 0, 41_000, "v", 18_240, 6_000, tokensOut, 6, 1, ForemanPrices.Known, null, null, null);

    [Fact]
    public void Monitored_reads_last_nights_seconds_cost_tokens_and_calls_and_the_cost_line_oldest_first()
    {
        var monitored = ForemanProofs.Monitored([Night(3, "done", 1_000), Night(2, "done"), Night(1, "failed")], new DateOnly(2026, 12, 3));
        Assert.Equal((41.0, 18_240L + 1_000, 6, 1, "fine"), (monitored!.Seconds, monitored.Tokens, monitored.ToolCalls, monitored.Retries, monitored.Tone));
        Assert.Equal([Math.Round(Night(2, "done").Cost, 4), Math.Round(Night(3, "done", 1_000).Cost, 4)], monitored.Nights);
        Assert.Null(ForemanProofs.Monitored([Night(1, "failed")], new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void Monitored_is_amber_after_a_failed_night_or_at_four_dollars_and_red_after_three_silent_nights_or_at_five()
    {
        var tonight = new DateOnly(2026, 12, 10);
        Assert.Equal("amber", ForemanProofs.Monitored([Night(10, "failed"), Night(9, "done")], tonight)!.Tone);
        Assert.Equal("amber", ForemanProofs.Monitored([Night(10, "done", 2_000_000)], tonight)!.Tone);
        Assert.Equal("red", ForemanProofs.Monitored([Night(10, "done", 2_600_000)], tonight)!.Tone);
        Assert.Equal("red", ForemanProofs.Monitored([Night(7, "done")], tonight)!.Tone);
        Assert.Equal("fine", ForemanProofs.Monitored([Night(10, "done"), Night(30, "done", 2_600_000, month: 11)], tonight)!.Tone);
    }

    [Fact]
    public void The_tiles_are_drawn_only_when_all_three_read()
    {
        var hosted = new ForemanHosted("gpt-5-mini", "foundry-theyard-ss", "foreman-mini", 1, "fine");
        var evaluated = new ForemanEvaluated(11, 12, 10, 1, "u", "2026-12-01", "fine");
        var monitored = ForemanProofs.Monitored([Night(1, "done")], new DateOnly(2026, 12, 1));
        Assert.NotNull(ForemanProofs.All(hosted, evaluated, monitored));
        Assert.Null(ForemanProofs.All(null, evaluated, monitored));
        Assert.Null(ForemanProofs.All(hosted, null, monitored));
        Assert.Null(ForemanProofs.All(hosted, evaluated, null));
    }

    [Fact]
    public async Task The_recorded_night_answers_the_hosted_tile_with_no_azure()
    {
        var golden = GoldenCase.Read(ForemanMode.RecordedPath(Repo.Root()));
        Assert.Equal("fine", (await new RecordedNight(golden, "v", TimeProvider.System).HostedAsync(CancellationToken.None))!.Tone);
    }
}
