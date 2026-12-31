using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// Where each resource card turns amber and red (ADR: One frame for every resource): every
/// number CloudThresholds holds, and each card's dial and rows held to them with fifteen minutes
/// of fixed readings; a capped hour on the telemetry workspace is red at once.
/// </summary>
public class CloudThresholdTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A card's inputs with one reading held for fifteen minutes and an hour of facts.</summary>
    private static ResourceCardInputs Held(string reading, double value, IReadOnlyDictionary<string, string?>? facts = null, IReadOnlyDictionary<string, double?>? sums = null, int minutes = 15)
    {
        var lastHour = Enumerable.Range(0, minutes)
            .Select(i => new ResourceMinute(Now.AddMinutes(i - minutes), new Dictionary<string, double?> { [reading] = value }, "1.0.3.171"))
            .ToList();
        var bucket = new ResourceBucket(Now.AddMinutes(-15), minutes, new Dictionary<string, double?> { [reading] = value }, new Dictionary<string, double?> { [reading] = value }, sums ?? new Dictionary<string, double?>(), "1.0.3.171");
        var hours = facts is null ? new List<ResourceHour>() : [new ResourceHour(Now.AddHours(-1), "/subscriptions/s/resourceGroups/RG-THEYARD-SS/providers/T/x", "tenant", facts, [])];
        return new ResourceCardInputs("24h", TimeSpan.FromHours(24), Now, new PlanHistoryAvailability(true, "kept in Cosmos DB, 31 days"), lastHour, [bucket], [bucket], hours, 1.23);
    }

    // #region cloud-threshold-tests
    /// <summary>
    /// The document count is the newest minute that counted any: the open five-minute bucket reads 0, and the card read
    /// "0 documents" over an account of 3.5 million. An hour that counted none says it is not read.
    /// </summary>
    [Fact]
    public void The_cosmos_card_counts_documents_from_the_newest_minute_that_counted_any()
    {
        var counted = Held("documents", 3_532_492, new Dictionary<string, string?> { ["container_count"] = "25", ["throughput"] = "1000" });
        var lastHour = counted.LastHour.Concat([new ResourceMinute(Now, new Dictionary<string, double?> { ["documents"] = 0 }, "1.0.3.171")]).ToList();
        var view = CosmosCard.View(counted with { LastHour = lastHour });

        Assert.Equal("3,532,492 documents", view.Rows.Single(r => r.Key == "keeping").Answer);
        Assert.Equal("3,532,492", view.Readout.Lines.Single(l => l.Label == "Documents").Value);
        Assert.Null(CosmosCard.Documents(Held("documents", 0)));
        Assert.Equal("not read yet", CosmosCard.View(Held("documents", 0, new Dictionary<string, string?> { ["throughput"] = "1000" })).Rows.Single(r => r.Key == "keeping").Answer);
    }

    [Fact]
    public void Every_cards_lines_are_the_numbers_the_record_names()
    {
        Assert.Equal((60d, 90d), CloudThresholds.SqlDtu);
        Assert.Equal((70d, 85d), CloudThresholds.SqlSpace);
        Assert.Equal((70d, 90d), CloudThresholds.CosmosThroughput);
        Assert.Equal((70d, 90d), CloudThresholds.CosmosStorage);
        Assert.Equal((70d, 90d), CloudThresholds.InsightsIngestion);
        Assert.Equal((50d, 90d), CloudThresholds.InsightsDropped);
        Assert.Equal((60d, 85d), CloudThresholds.MailSends);
        Assert.Equal((5d, 10d), CloudThresholds.MailBounces);
        Assert.Equal((80d, 100d), CloudThresholds.EdgeCredits);
        Assert.Equal((5d, 2d, 0.589), (CloudThresholds.EdgeCreditsLeftShare, CloudThresholds.EdgeCreditsLeftDays, CloudThresholds.EdgeRequestCreditsPerBandwidthCredit));
        Assert.Equal((50d, 80d), CloudThresholds.EdgeMisses);
        Assert.Equal((200d, 400d), CloudThresholds.ClaudeDay);
        Assert.Equal((80d, 95d), CloudThresholds.ClaudePlanWeek);
        Assert.Equal(1_200d, CloudThresholds.ClaudeRunSeconds);
        Assert.Equal((5d, 10d), CloudThresholds.MergerWait);
        Assert.Equal(5d, CloudThresholds.CosmosThrottledShare);
        Assert.Equal(250d, CloudThresholds.CosmosPointLatencyMs);
        Assert.Equal(10d, CloudThresholds.BoxSwapShare);
        Assert.Equal(256L * 1024 * 1024, CloudThresholds.BoxSwapBytes);
        Assert.Equal(1024L * 1024, CloudThresholds.BoxPagingBps);
        Assert.Equal(10d, CloudThresholds.BoxMemoryPressure);
        Assert.Equal(90d, CloudThresholds.BoxSwapNearlyFull);
    }

    [Theory]
    [InlineData(30, "good")]
    [InlineData(59, "info")]
    [InlineData(60, "warning")]
    [InlineData(90, "alarm")]
    public void The_sql_card_turns_at_sixty_and_ninety_per_cent_DTU(double dtu, string tone) =>
        Assert.Equal(tone, SqlCard.View(Held("dtu", dtu, new Dictionary<string, string?> { ["dtu"] = "5", ["max_gb"] = "2" })).Dials[0].Tone);


    [Fact]
    public void The_sql_card_lists_the_database_it_reads_and_reads_its_size_from_the_record()
    {
        var view = SqlCard.View(Held("storage_gb", 1.8, new Dictionary<string, string?> { ["dtu"] = "5", ["max_gb"] = "2", ["served_by"] = "theyard.stevenstout.biz, on APP-THEYARD-ONE-SS" }));
        Assert.Equal(90, view.Dials[1].Percent);
        Assert.Equal("alarm", view.Dials[1].Tone);
        var databases = view.Rows[0].Table;
        Assert.Equal(["Database", "Type", "Size", "Read by this card"], databases.Columns);
        Assert.Single(databases.Rows);
        // What runs on it is this process's own settings, never a name written down.
        Assert.Equal("theyard.stevenstout.biz, on APP-THEYARD-ONE-SS", view.Rows.Single(r => r.Key == "runs").Answer);
    }


    [Fact]
    public void The_cosmos_card_reads_against_the_throughput_the_account_provisions_and_marks_every_throttled_bucket()
    {
        var view = CosmosCard.View(Held("ru_per_s", 900, new Dictionary<string, string?> { ["container_count"] = "17", ["throughput"] = "1000" }, new Dictionary<string, double?> { ["throttled"] = 6, ["requests"] = 100 }));
        Assert.Equal(90, view.Dials[0].Percent);
        Assert.Equal("alarm", view.Dials[0].Tone);
        // The row reads the worse of its two: the throttles past five per cent warn, and the throughput's red at 90 % wins.
        Assert.Equal("alarm", view.Rows.Single(r => r.Key == "throttling").Tone);
        Assert.Equal("warning", CosmosCard.ThrottleTone(6, 100, PlanTone.Good));
        // Inside the five per cent band the row is the throughput's own tone, red here at 90 % held.
        Assert.Equal("alarm", CosmosCard.View(Held("ru_per_s", 900, new Dictionary<string, string?> { ["throughput"] = "1000" }, new Dictionary<string, double?> { ["throttled"] = 4, ["requests"] = 100 })).Rows.Single(r => r.Key == "throttling").Tone);
        // A throttled bucket is a tally on the time axis, not a full-height line: only what Azure did is drawn at full height.
        Assert.Contains(view.Chart.Marks, mark => mark.Kind == "count" && mark.Title.Contains("429", StringComparison.Ordinal));
        Assert.DoesNotContain(view.Chart.Marks, mark => mark.Kind == "event" && mark.Title.Contains("429", StringComparison.Ordinal));
    }


    [Fact]
    public void The_cosmos_card_is_red_only_when_a_429_reached_the_application_and_amber_when_its_end_to_end_latency_passes_the_line()
    {
        // The store log writes a point operation the SDK gave up on as "failed: 429" and a query as "failed: TooManyRequests".
        Assert.True(CosmosCard.GaveUpOn429("failed: 429"));
        Assert.True(CosmosCard.GaveUpOn429("failed: TooManyRequests"));
        Assert.False(CosmosCard.GaveUpOn429("200"));
        Assert.False(CosmosCard.GaveUpOn429("failed: 404"));
        Assert.False(CosmosCard.GaveUpOn429("100 document(s) in 1 page(s)"));

        StoreOperation Op(string kind, long ms, string outcome = "200") => new(Now, "plan", kind, "", [], "pinned", 1, 1, ms, outcome, null, null);
        var ring = Enumerable.Range(0, 19).Select(i => Op(StoreOperationKind.PointRead, 40 + i)).Append(Op(StoreOperationKind.PointWrite, 900, "failed: 429")).Append(Op(StoreOperationKind.Query, 4_000)).ToList();
        var facts = CosmosStoreFacts.StoreFacts(ring, ring);
        // Twenty point operations are under the hundred the latency line reads: counted, and no p95 is written.
        Assert.Equal(("21", "1", "20", null), (facts["store_operations"], facts["gave_up_429"], facts["point_sample"], facts["point_p95_ms"]));

        var quiet = new Dictionary<string, double?> { ["throttled"] = 10, ["requests"] = 100_000 };
        string ToneWith(IReadOnlyDictionary<string, string?> store) =>
            CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?>(store) { ["throughput"] = "1000" }, quiet)).Rows.Single(r => r.Key == "throttling").Tone;
        Assert.Equal("alarm", ToneWith(facts));
        // An hour kept before the sample, with a p95 of one ring and no count beside it, is not judged on latency.
        Assert.Equal("good", ToneWith(new Dictionary<string, string?> { ["store_operations"] = "200", ["gave_up_429"] = "0", ["point_p95_ms"] = "251" }));
        Assert.Equal("warning", ToneWith(new Dictionary<string, string?> { ["store_operations"] = "200", ["gave_up_429"] = "0", ["point_sample"] = "100", ["point_p95_ms"] = "251" }));
        // A latency warning never hides the throughput's own red.
        Assert.Equal("alarm", CosmosCard.ThrottleTone(10, 100_000, PlanTone.Alarm, 0, 900));
        var row = CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?>(facts) { ["throughput"] = "1000" }, quiet)).Rows.Single(r => r.Key == "throttling");
        Assert.Equal("of the newest 21 operations this site made, 1 ran out of the SDK's retries on a 429 (red at one) · point reads and writes: 20 of the newest 100 the latency line reads are kept, so latency is not judged yet", row.Detail[2].Text);
        var judged = CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["throughput"] = "1000", ["store_operations"] = "200", ["gave_up_429"] = "0", ["point_sample"] = "100", ["point_p95_ms"] = "58" }, quiet)).Rows.Single(r => r.Key == "throttling");
        Assert.Equal("of the newest 200 operations this site made, 0 ran out of the SDK's retries on a 429 (red at one) · point reads and writes p95 58 ms end to end over the newest 100, amber past 250 ms", judged.Detail[2].Text);
        var old = CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["throughput"] = "1000", ["store_operations"] = "200", ["gave_up_429"] = "0", ["point_p95_ms"] = "58" }, quiet)).Rows.Single(r => r.Key == "throttling");
        Assert.EndsWith("· point reads and writes: not counted yet, latency is judged over the newest 100", old.Detail[2].Text, StringComparison.Ordinal);
    }

    /// <summary>
    /// 30 December: the row was amber on two kept hours over 250 ms that read the same rolling ring of the newest two
    /// hundred operations twice, 31 to 51 point reads in it, so its p95 was the second or third slowest call: 297 and
    /// 285 ms were one read each. The line stays 250 and judges one p95 over the site's newest hundred point
    /// operations, so five slow calls in a hundred stay green and six turn it amber, and under a hundred it is not
    /// judged (ADR-102, the addendum "a red is earned", on Cosmos latency, and its addendum on one sample of a hundred).
    /// </summary>
    [Theory]
    [InlineData(100, 5, "good")]
    [InlineData(100, 6, "warning")]
    [InlineData(99, 99, "good")]
    public void Cosmos_latency_is_one_p95_over_the_site_s_newest_hundred_point_operations(int points, int slow, string tone)
    {
        StoreOperation Op(int i) => new(Now.AddSeconds(-i), "catalogue", StoreOperationKind.PointRead, "", [], "pinned", 1, 1, i < slow ? 390 : 39, "200", null, null);
        var sample = Enumerable.Range(0, points).Select(Op).ToList();
        var facts = new Dictionary<string, string?>(CosmosStoreFacts.StoreFacts(sample, sample)) { ["throughput"] = "1000" };
        var card = CosmosCard.View(Held("ru_per_s", 4, facts, new Dictionary<string, double?> { ["throttled"] = 56, ["requests"] = 10_000 }));

        var row = card.Rows.Single(r => r.Key == "throttling");
        Assert.Equal(tone, row.Tone);
        Assert.Equal("info", card.Readout.Lines.Single(l => l.Label == "Throttled").Tone);
        Assert.Equal(points == 100 ? (slow > 5 ? "390" : "39") : null, facts["point_p95_ms"]);
        // An amber set by latency alone names the latency line, never the 429 share's that the rules table lists first for the row.
        var evidence = CardEvidence.Attach(card, "cosmosdb").Rows.Single(r => r.Key == "throttling").Detail.Where(line => line.Text.StartsWith("Needs ", StringComparison.Ordinal)).ToList();
        Assert.Equal(tone == "warning" ? 1 : 0, evidence.Count);
        Assert.All(evidence, line => Assert.Contains("one p95 over the site's newest 100 point operations", line.Text, StringComparison.Ordinal));
        // A sample longer than the line reads is cut to the newest hundred.
        var more = Enumerable.Range(0, 150).Select(Op).ToList();
        Assert.Equal("100", CosmosStoreFacts.StoreFacts(more, more)["point_sample"]);
    }

    [Fact]
    public void The_cosmos_card_judges_the_site_s_own_throttles_and_counts_the_live_tests_apart()
    {
        // 22 October, read live: the split by container counted 943 throttles in 24 hours, 825 of
        // them on the live tests' copies (tests-*), on an account at 0 % of its thousand RU/s. The
        // card read amber on them.
        var sums = new Dictionary<string, double?> { ["throttled"] = 943, ["throttled_tests"] = 825, ["requests"] = 280_000, ["requests_tests"] = 140_000 };
        var view = CardFrame.Complete(CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["container_count"] = "25", ["throughput"] = "1000" }, sums)), "ARM record");
        var row = view.Rows.Single(r => r.Key == "throttling");
        // The answer says the number the tone judged, the share of the site's own requests, before the count, so the
        // row never reads a hundred throttles and good in one breath.
        Assert.Equal("0.08 % of the site's requests (118 of 140,000)", row.Answer);
        Assert.Equal("good", row.Tone);
        Assert.StartsWith("the site's 429s in the window, retried by the SDK · green to 5 %, which Microsoft calls a healthy sign", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Contains("throttled 825 more times", row.Detail[1].Text, StringComparison.Ordinal);
        Assert.Equal("fine", view.Tone);

        // 17 November, read live: 1.86 % of the site's own requests (5,273 of 283,314) at 3.3 ms read amber at the old 1 %
        // line. Inside Microsoft's one to five per cent band it is green; past five per cent it is amber, whatever the tests did.
        var today = new Dictionary<string, double?> { ["throttled"] = 5_273, ["throttled_tests"] = 0, ["requests"] = 283_314 };
        Assert.Equal("good", CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["throughput"] = "1000" }, today)).Rows.Single(r => r.Key == "throttling").Tone);
        var busy = new Dictionary<string, double?> { ["throttled"] = 7_100, ["throttled_tests"] = 0, ["requests"] = 140_000 };
        Assert.Equal("warning", CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["throughput"] = "1000" }, busy)).Rows.Single(r => r.Key == "throttling").Tone);

        // Throttles with no requests read to weigh them against warn, as any 429 did before; tests not read yet say so.
        var unweighed = CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["throughput"] = "1000" }, new Dictionary<string, double?> { ["throttled"] = 3 })).Rows.Single(r => r.Key == "throttling");
        Assert.Equal("warning", unweighed.Tone);
        Assert.Equal("3 throttled, no requests read to weigh them against", unweighed.Answer);

        // No throttle at all is the throughput's own tone, read or not; requests read as zero are not weighed against.
        Assert.Equal("good", CosmosCard.ThrottleTone(0, null, PlanTone.Good));
        var zero = CosmosCard.View(Held("ru_per_s", 4, new Dictionary<string, string?> { ["throughput"] = "1000" }, new Dictionary<string, double?> { ["throttled"] = 3, ["requests"] = 0 })).Rows.Single(r => r.Key == "throttling");
        Assert.Equal("3 throttled, no requests read to weigh them against", zero.Answer);
        Assert.Contains("not read yet", unweighed.Detail[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_free_tier_allowance_and_the_basic_read_rate_apply_only_while_the_record_says_so()
    {
        // The free tier's 25 GB and Basic's 1,000 reads a minute are the two ceilings no record
        // states; 1.0.4.0 measured every account and every registry against them (the review of
        // 1.0.4.0, finding 7). On: the dial reads against the ceiling. Off, or another tier: no
        // ceiling, the dial says so, and nothing is amber on a figure that does not apply.
        var free = CosmosCard.View(Held("storage_gb", 20, new Dictionary<string, string?> { ["free_tier"] = "on", ["throughput"] = "1000" }));
        Assert.Equal(80, free.Dials[1].Percent);
        Assert.Contains("of 25 GB", free.Dials[1].Absolute, StringComparison.Ordinal);
        var paid = CosmosCard.View(Held("storage_gb", 20, new Dictionary<string, string?> { ["free_tier"] = "off", ["throughput"] = "1000" }));
        Assert.Null(paid.Dials[1].Percent);
        Assert.Contains("no free-tier allowance", paid.Dials[1].Absolute, StringComparison.Ordinal);
    }

    /// <summary>The registry card turns red only on an image an anonymous pull cannot read, which a roll cannot pull.</summary>
    [Fact]
    public void The_registry_card_is_red_only_when_an_image_cannot_be_pulled_without_a_credential()
    {
        var open = RegistryCard.View(Held("unused", 0, RegistryCard.Facts([new GhcrImage("theyard", true, 7, "v1"), new GhcrImage("theyard-render", true, 7, "v1")], null)));
        var closed = RegistryCard.View(Held("unused", 0, RegistryCard.Facts([new GhcrImage("theyard", true, 7, "v1"), new GhcrImage("theyard-render", false, 0, null)], null)));
        Assert.Equal("good", open.Dials[0].Tone);
        Assert.Equal("alarm", closed.Dials[0].Tone);
        Assert.Equal(50, closed.Dials[0].Percent);
    }


    [Fact]
    public void A_capped_hour_on_the_insights_card_is_red_because_its_data_is_lost()
    {
        var facts = new Dictionary<string, string?> { ["cap_gb"] = "1", ["cap_from"] = "the workspace" };
        Assert.Equal("good", InsightsCard.View(Held("ingest_today_gb", 0.2, facts)).Rows.Single(r => r.Key == "dropped").Tone);
        var capped = InsightsCard.View(Held("ingest_today_gb", 0.95, facts, new Dictionary<string, double?> { ["capped"] = 1 }));
        Assert.Equal("alarm", capped.Rows.Single(r => r.Key == "dropped").Tone);
        Assert.Equal("alarm", capped.Dials[0].Tone);
        Assert.Contains(capped.Chart.Marks, mark => mark.Title == "The daily cap stopped collection");
        // An hourly source keeps one document an hour, so its newest reading speaks at once: the
        // live workspace read 0.098 of its 0.1 GB cap on 18 October, and that is red, not information.
        var nearCap = InsightsCard.View(Held("ingest_today_gb", 0.098, new Dictionary<string, string?> { ["cap_gb"] = "0.1" }, minutes: 1));
        Assert.Equal("alarm", nearCap.Dials[0].Tone);
        Assert.Equal("alarm", nearCap.Rows.Single(r => r.Key == "cap").Tone);
        // No cap set is information, not a fault: the dial says when ingestion is too much.
        Assert.Equal("info", InsightsCard.View(Held("ingest_today_gb", 0.2, new Dictionary<string, string?>())).Rows.Single(r => r.Key == "cap").Tone);
    }


    [Theory]
    [InlineData(4, "good")]
    [InlineData(5, "warning")]
    [InlineData(10, "alarm")]
    public void The_mail_card_turns_at_five_and_ten_per_cent_bounced(double bounced, string tone)
    {
        var sums = new Dictionary<string, double?> { ["delivered"] = 100 - bounced, ["bounced"] = bounced };
        Assert.Equal(tone, MailCard.View(Held("sends", 1, new Dictionary<string, string?>(), sums)).Dials[1].Tone);
    }


    [Fact]
    public void The_edge_card_says_in_a_sentence_when_there_is_no_token_and_names_its_own_retirement()
    {
        var view = EdgeCard.View(Held("credits", 270), configured: false, "theyard-edge", new DateOnly(2026, 10, 30));
        Assert.False(view.Available);
        Assert.Equal("NETLIFY_TOKEN is not set, so the edge is not read.", view.Note);
        Assert.Null(view.Resource!.Href);
        // With no allowance read from Netlify the credits are not judged: no typed allowance stands in for it.
        var unread = EdgeCard.View(Held("credits", 270), configured: true, "theyard-edge", new DateOnly(2026, 10, 30)).Dials[0];
        Assert.Equal(("info", "270", "allowance not read"), (unread.Tone, unread.Big, unread.Absolute));
        Assert.StartsWith("until Oct 30", view.Rows.Single(r => r.Key == "needed").Answer, StringComparison.Ordinal);
        // A token that answers but cannot see the site is a sentence too, as the first live roll found.
        var unseen = EdgeCard.View(Held("credits", 0, new Dictionary<string, string?> { ["token"] = "set", ["site"] = "the token sees 0 sites and none is theyard-edge" }), configured: true, "theyard-edge", new DateOnly(2026, 10, 30));
        Assert.Equal("NETLIFY_TOKEN is set, but the token sees 0 sites and none is theyard-edge, so the edge is not read.", unseen.Note);
    }

    /// <summary>
    /// The cache dial reads the newest hour's per-address statuses, the sample its own detail
    /// prints, never a kept minute an hour behind it: a minute that still says 0 under a sample
    /// of four hits reads 100 and green (ADR: One frame for every resource, the addendum on one
    /// sample for the dial and the detail).
    /// </summary>
    [Fact]
    public void The_edge_cache_dial_reads_the_sample_its_detail_prints()
    {
        const string fourHits = "/assets/index-x.js \"Netlify Edge\"; hit; ttl=31536000 · /og.png \"Netlify Edge\"; hit; ttl=86400 · /api/facets \"Netlify Edge\"; hit; ttl=15 · /api/docs/readme \"Netlify Edge\"; hit; ttl=86400";
        var facts = new Dictionary<string, string?> { ["token"] = "set", ["sampled"] = "/assets/index-x.js, /og.png, /api/facets, /api/docs/readme", ["cache_status"] = fourHits };
        var view = EdgeCard.View(Held("cache_hit", 0, facts), configured: true, "theyard-edge", new DateOnly(2026, 10, 30));

        var dial = view.Dials.Single(d => d.Name == "Cache hits");
        Assert.Equal(100.0, dial.Percent);
        Assert.Equal("good", dial.Tone);
        Assert.Equal("good", view.Rows.Single(r => r.Key == "cached").Tone);
        Assert.StartsWith("100 %", view.Rows.Single(r => r.Key == "cached").Answer, StringComparison.Ordinal);
        // The sparkline's newest value and the chart's newest point are the dial's sample too.
        Assert.Equal(dial.Percent, view.Sparks.Single(spark => spark.Name.StartsWith("Cache hits", StringComparison.Ordinal)).Values[^1]);
        Assert.Equal(dial.Percent, view.Chart.Series.Single(series => series.Name == "Cache hits").Points[^1].Value);
        // Before any sample, the kept minutes stand as they are.
        var unsampled = EdgeCard.View(Held("cache_hit", 25), configured: true, "theyard-edge", new DateOnly(2026, 10, 30));
        Assert.Equal(25.0, unsampled.Sparks.Single(spark => spark.Name.StartsWith("Cache hits", StringComparison.Ordinal)).Values[^1]);

        // An address that did not answer is left out; one with no Cache-Status is a miss.
        Assert.Equal(((double?)50.0, 2), NetlifyEdge.ShareOf("/a \"Netlify Edge\"; hit · /b no Cache-Status · /c did not answer"));
        Assert.Equal(((double?)null, 0), NetlifyEdge.ShareOf(null));
    }
    /// <summary>
    /// An hourly card's hour is asked before its minute, so a minute that carries what the hour
    /// sampled carries this hour's sample, not the one before (the edge's cache share).
    /// </summary>
    [Fact]
    public async Task An_hourly_card_s_minute_carries_the_sample_its_own_hour_took()
    {
        double? sample = 0;
        var card = new ResourceCard("edge", "edge", "theyard-edge", ["cache_hit"],
            (_, now, version, _) => Task.FromResult<IReadOnlyList<ResourceMinute>>([new ResourceMinute(now, new Dictionary<string, double?> { ["cache_hit"] = sample }, version)]),
            (hour, _, _) =>
            {
                sample = 100;
                return Task.FromResult(new ResourceHour(hour, "", null, new Dictionary<string, string?>(), []));
            },
            inputs => EdgeCard.View(inputs, configured: true, "theyard-edge", new DateOnly(2026, 10, 30)), Hourly: true);
        var keep = new MemoryResourceHistory("kept in the test");
        var recorder = new CloudRecorder([(card, keep)], new BuildInfo("test", "test"), TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<CloudRecorder>.Instance);

        await recorder.RecordOnceAsync("edge", CancellationToken.None);

        Assert.Equal(100.0, (await keep.NewestAsync(1, CancellationToken.None)).Single().Values["cache_hit"]);
    }
    /// <summary>
    /// One tone rule for information (ADR: One frame for every resource, the addendum of 1.0.4.23): the
    /// identity holding no role that runs a query is information on the Insights card as it is on the
    /// registry and nightly cards; the mail card's Azure row alarms on an unplanned event the way SQL's
    /// and the plan's do; and a tier the record does not state leaves the spec line and is said on a
    /// readout line in a sentence.
    /// </summary>
    [Fact]
    public void Information_never_lifts_a_card_and_an_unplanned_event_on_mail_does()
    {
        var refused = InsightsCard.View(Held("ingest_today_gb", 0.01, new Dictionary<string, string?> { ["query"] = "refused" }));
        Assert.Equal("info", refused.Rows.Single(r => r.Key == "dropped").Tone);

        var quiet = Held("sends", 1, new Dictionary<string, string?>());
        var restarted = quiet with { Hours = [quiet.Hours[0] with { Events = [new PlanEvent(Now.AddMinutes(-30), "restart", "Restart", "acs-test", Planned: false)] }] };
        Assert.Equal("alarm", MailCard.View(restarted).Rows.Single(r => r.Key == "azure").Tone);
        Assert.Equal("good", MailCard.View(quiet).Rows.Single(r => r.Key == "azure").Tone);

        Assert.Equal("tier not stated by the record", MailCard.View(quiet).Readout.Lines.Single(l => l.Label == "Tier").Value);
        Assert.Equal("Standard", MailCard.View(Held("sends", 1, new Dictionary<string, string?> { ["tier"] = "Standard" })).Readout.Lines.Single(l => l.Label == "Tier").Value);
    }

    /// <summary>The recorder's log line says which read failed: the hour's when the hour threw, else the minute's.</summary>
    [Fact]
    public void A_failed_read_names_its_part_and_an_unkept_card_is_asked_once_a_minute()
    {
        var hour = new HttpRequestException("refused");
        hour.Data[CloudRecorder.PartKey] = "hour";
        Assert.Equal("hour", CloudRecorder.PartOf(hour));
        Assert.Equal("minute", CloudRecorder.PartOf(new HttpRequestException("refused")));

        var reader = new CloudReader([], null, (_, _) => Task.FromResult<double?>(null), TimeProvider.System);
        Assert.True(reader.Due("nightly", Now));
        Assert.False(reader.Due("nightly", Now.AddSeconds(30)));
        Assert.True(reader.Due("nightly", Now.AddSeconds(61)));
        Assert.True(reader.Due("insights", Now.AddSeconds(30)));
    }
    // #endregion cloud-threshold-tests
}
