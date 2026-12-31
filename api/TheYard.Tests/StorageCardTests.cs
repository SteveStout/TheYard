using System.Text.Json;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The job-hunt share card and the blob service card (ADR: One frame for every resource, the addendum on the
/// storage cards): what each row says with nothing read, one read and many; the grade under half the alert's
/// line, at half and at the line; the blob card red when anything is public; every row and line sourced; and
/// the hourly series and the blob listing read back from recorded answers.
/// </summary>
public sealed partial class StorageCardTests
{
    private static readonly DateTimeOffset Noon = new(2026, 10, 24, 15, 0, 0, TimeSpan.Zero);

    private static ResourceCardInputs Inputs(double perMinute, IReadOnlyDictionary<string, string?> facts, int minutes = 60)
    {
        var values = new Dictionary<string, double?> { ["transactions"] = perMinute, ["listings"] = perMinute / 3, ["reads"] = perMinute / 3, ["writes"] = perMinute / 3, ["used_gb"] = 29, ["files"] = 9_668 };
        var lastHour = Enumerable.Range(0, minutes).Select(i => new ResourceMinute(Noon.AddMinutes(i - minutes), values, "test")).ToList();
        var bucket = new ResourceBucket(Noon.AddMinutes(-5), 5, values, values, values, "test");
        return new ResourceCardInputs("24h", TimeSpan.FromDays(1), Noon, new PlanHistoryAvailability(true, "kept in the test"), lastHour, [bucket], [bucket],
            [new ResourceHour(Noon.AddHours(-1), "/subscriptions/s/resourceGroups/RG-JOBHUNT-SS/providers/Microsoft.Storage/storageAccounts/stjobhuntss/fileServices/default/shares/jobhunt", "tenant", facts, [])], 0.31);
    }

    private static Dictionary<string, string?> ShareFacts() => new(StringComparer.Ordinal)
    {
        ["alert_threshold"] = "20000",
        ["alert_enabled"] = "true",
        ["quota_gb"] = "100",
        ["tier"] = "Transaction optimized",
        ["sku"] = "Standard_LRS",
        ["auth_hour"] = "AccountKey=6048;SAS=459",
        ["api_rows"] = "ListFiles\t2,390\t57,000\nCreateDirectory\t40\t52,000",
        ["cost_today"] = "0.31",
        ["cost_yesterday"] = "24.99",
        ["cost_month"] = "44.38",
        ["cost_rows"] = "2026-10-23\t$24.99\t\n2026-10-24\t$0.31\t",
        ["listings_hourly"] = Series.Encode(Enumerable.Range(0, 168).ToDictionary(i => Noon.AddHours(i - 168), _ => 2_400d)),
        ["tx_hourly"] = Series.Encode(Enumerable.Range(0, 720).ToDictionary(i => Noon.AddHours(i - 720), i => i < 690 ? 6_500d : 1_200_000d)),
    };

    /// <summary>
    /// By the owner's colour rule the dial under the alert's line is information, not amber: on 17 November it read amber
    /// at 59.78 % of the 20,000 line while the walking row beside it answered No. Red stays at the line.
    /// </summary>
    [Theory]
    [InlineData(100, "info")]
    [InlineData(9_990.0 / 60, "info")]
    [InlineData(10_000.0 / 60, "info")]
    [InlineData(19_990.0 / 60, "info")]
    [InlineData(20_000.0 / 60, "alarm")]
    public void The_share_is_information_under_the_alert_s_line_and_red_at_it(double perMinute, string tone)
    {
        var card = ShareCard.View(Inputs(perMinute, ShareFacts()));

        Assert.Equal(tone, card.Dials[0].Tone);
        Assert.Equal("of 20,000", card.Dials[0].Absolute);
        Assert.EndsWith(tone == "alarm" ? "at or over the alert's 20,000." : "the ring counts every transaction against the alert's 20,000.", card.Dials[0].Evidence, StringComparison.Ordinal);
        // Lit, the dial keeps its own sentence in front and the rule's action and line follow it.
        var lit = CardEvidence.Attach(card, "share").Dials[0];
        Assert.True(tone != "alarm" || (lit.Evidence!.StartsWith("Red: ", StringComparison.Ordinal) && lit.Evidence.Contains(" Needs ", StringComparison.Ordinal) && lit.Evidence.Contains("(the line: ", StringComparison.Ordinal)), lit.Evidence);
        Assert.Equal("The job-hunt share", card.Title);
    }

    [Fact]
    public void The_share_s_four_questions_answer_from_what_was_read_and_say_so_when_nothing_was()
    {
        var card = ShareCard.View(Inputs(100, ShareFacts()));

        Assert.Equal(["reading", "cost", "walking", "on"], card.Rows.Select(r => r.Key));
        Assert.Equal("6,000", card.Rows[0].Answer);
        Assert.Equal(2, card.Rows[0].Table.Rows.Count);
        Assert.Contains("turn on the share's diagnostic log", card.Rows[0].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("$0.31", card.Rows[1].Answer);
        Assert.Equal("No", card.Rows[2].Answer);
        Assert.Equal("9,668 files", card.Rows[3].Answer);
        Assert.Contains("the job hunt's Function, by the account key: 6,048", card.Readout.Lines.Single(l => l.Label == "Who reads it on a timer").Value, StringComparison.Ordinal);

        var empty = ShareCard.View(Inputs(100, new Dictionary<string, string?>(), minutes: 0));
        Assert.Equal("not on the bill yet", empty.Rows[1].Answer);
        Assert.Equal("not read yet", empty.Rows[2].Answer);
        Assert.Equal("not read yet", empty.Rows[0].Answer);
        Assert.Equal(("not read", "Not read: the alert's line is not read."), (empty.Dials[0].Absolute, empty.Dials[0].Evidence));
    }

    [Fact]
    public void An_hour_kept_before_the_bill_was_read_says_not_read_on_both_cards_never_a_day_that_cost_nothing()
    {
        // 25 October 12:47 CDT: the site rolled at 12:28, Cost Management answered its first read with 429, and the
        // share card said "$0.00 today so far, yesterday $0.00, this month $0.00" beside a bill of $45.01 for the
        // account over thirty days, because the hour was kept from an empty bill.
        var hour = new DateTimeOffset(2026, 10, 25, 17, 0, 0, TimeSpan.Zero);
        var unread = new Dictionary<string, string?>(StringComparer.Ordinal);
        ShareKeeping.CostFacts(unread, CostKept.Empty, "stjobhuntss", hour);
        Assert.Equal("yes", unread[ShareKeeping.CostUnread]);
        Assert.False(unread.ContainsKey("cost_today"));
        Assert.False(unread.ContainsKey("cost_month"));

        var facts = ShareFacts();
        facts.Remove("cost_today");
        facts.Remove("cost_yesterday");
        facts.Remove("cost_month");
        facts.Remove("cost_rows");
        foreach (var (key, value) in unread)
        {
            facts[key] = value;
        }
        var share = ShareCard.View(Inputs(100, facts)).Rows.Single(r => r.Key == "cost");
        var blob = BlobCard.View(Inputs(1, facts), new BlobLines(1e9, 1.8e9)).Rows.Single(r => r.Key == "cost");
        Assert.All([share, blob], row => Assert.Equal("not read yet", row.Answer));
        Assert.All([share, blob], row => Assert.DoesNotContain("$0.00", string.Concat(row.Detail.Select(d => d.Text)), StringComparison.Ordinal));

        // A bill that was read and holds no line under the account's name says so: the month is not read, never $0.00.
        var read = new Dictionary<string, string?>(StringComparer.Ordinal);
        ShareKeeping.CostFacts(read, new CostKept([new CostDay("2026-10-25", "plan-theyard-ss", "microsoft.web/serverfarms", 0.62, "USD")], []), "stjobhuntss", hour);
        Assert.False(read.ContainsKey(ShareKeeping.CostUnread));
        Assert.Equal("yes", read[ShareKeeping.CostMissing]);
        Assert.False(read.ContainsKey("cost_month"));
        var missing = ShareCard.View(Inputs(100, new Dictionary<string, string?>(ShareFacts()) { [ShareKeeping.CostMissing] = "yes" })).Rows.Single(r => r.Key == "cost");
        Assert.Equal(("not on the bill yet", ShareKeeping.CostMissingWords), (missing.Answer, missing.Detail[0].Text));
        var blobMissing = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none", [ShareKeeping.CostMissing] = "yes" }), new BlobLines(1e9, 1.8e9)).Rows.Single(r => r.Key == "cost");
        Assert.Equal(("not on the bill yet", ShareKeeping.CostMissingWords), (blobMissing.Answer, blobMissing.Detail[0].Text));

        // The account's own line is the month, summed from its days.
        var billed = new Dictionary<string, string?>(StringComparer.Ordinal);
        ShareKeeping.CostFacts(billed, new CostKept([new CostDay("2026-10-24", "stjobhuntss", "microsoft.storage/storageaccounts", 1.25, "USD"), new CostDay("2026-10-25", "stjobhuntss", "microsoft.storage/storageaccounts", 0.75, "USD")], []), "stjobhuntss", hour);
        Assert.Equal("2.00", billed["cost_month"]);
    }

    [Fact]
    public void The_blob_reads_count_every_read_but_the_Functions_host_s_own_account_key()
    {
        // 25 October 14:20 CDT, read by authentication: a day's GetBlob were the account key's alone (the Functions host's
        // timers, leases and package) and the site's identity's were 0. The priced figure still leaves the key out.
        Assert.Equal("ApiName eq 'GetBlob' and Authentication ne 'AccountKey'", BlobCard.ReadFilter);
        Assert.Equal(BlobCard.ReadFilter, BlobCard.Metrics.Single(metric => metric.Reading == "reads").Filter);
        var row = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none" }), new BlobLines(1e9, 1.8e9)).Rows.Single(r => r.Key == "reading");
        Assert.Contains(row.Detail, d => d.Text.EndsWith("the Functions host's own reads, by the account key, are left out of the priced figure", StringComparison.Ordinal));
    }

    [Fact]
    public void The_share_s_dial_is_amber_under_the_line_only_when_the_walking_row_is()
    {
        Assert.Equal("warning", ShareCard.TransactionsTone(59.78, "warning"));
        Assert.Equal("info", ShareCard.TransactionsTone(59.78, "good"));
        Assert.Equal("alarm", ShareCard.TransactionsTone(100, "good"));
        Assert.Equal("info", ShareCard.TransactionsTone(null, "warning"));
    }

    /// <summary>
    /// The pictures' ring runs to the red line (ADR-102, the addendum on a dial's own words): both lines sit where they are,
    /// named in bytes, and the tone's rule does not move: 0.5 GB is fine, 1 GB amber, 1.8 GB red.
    /// </summary>
    [Theory]
    [InlineData(0.5, 27.8, "good")]
    [InlineData(1.0, 55.6, "warning")]
    [InlineData(1.8, 100.0, "alarm")]
    public void The_pictures_ring_runs_to_the_red_line_and_names_both_lines_in_bytes(double gb, double percent, string tone)
    {
        var card = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none", ["pictures_bytes"] = (gb * 1e9).ToString(System.Globalization.CultureInfo.InvariantCulture), ["pictures_count"] = "1304" }), new BlobLines(1e9, 1.8e9));
        var dial = card.Dials[0];

        Assert.Equal(percent, dial.Percent!.Value, 1);
        Assert.Equal((55.6, 100.0, "amber 1 GB", "red 1.8 GB"), (dial.Amber, dial.Red, dial.AmberText, dial.RedText));
        Assert.Equal(("1,304 pictures", tone), (dial.Absolute, dial.Tone));
        Assert.StartsWith("The site's own lines, not a quota: amber at 1 GB, red at 1.8 GB.", dial.Evidence, StringComparison.Ordinal);
    }

    /// <summary>
    /// Azure's Egress counts every byte out, traffic inside Azure included, and only internet egress is billed against
    /// the free 100 GB, so on 18 November the dial read 154.65 GB as 154 % "of the free 100 GB a month" for a number that
    /// is not the billable one. It is total egress now, read against no limit: no share, no marks, no chips, no 100 GB.
    /// </summary>
    [Fact]
    public void The_blob_card_s_second_dial_is_total_egress_read_against_no_limit_and_never_graded()
    {
        var card = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none", ["egress_month_bytes"] = "154647492023" }), new BlobLines(1e9, 1.8e9));
        var dial = card.Dials[1];

        Assert.Equal(("Blob total egress this month", "154.65 GB"), (dial.Name, dial.Big));
        Assert.Equal((null, null, null), (dial.Percent, dial.Amber, dial.Red));
        Assert.Equal("info", dial.Tone);
        Assert.Equal("this month", dial.Absolute);
        Assert.Equal("The blob service's own count, traffic inside Azure included, so not the billable figure. Not graded on this card.", dial.Evidence);
        Assert.DoesNotContain("100 GB", dial.Evidence, StringComparison.Ordinal);
        Assert.DoesNotContain(TheYard.Application.Shared.Cards.CardFrame.Chips(card.Dials, held: false), chip => chip.Label.StartsWith("Blob total egress", StringComparison.Ordinal));
        var line = card.Readout.Lines.Single(l => l.Label == "Blob total egress this month");
        Assert.Equal("154.65 GB, the blob service's, traffic inside Azure included", line.Value);
        Assert.Equal("Azure Monitor, Egress on the blob service", line.Source);
        Assert.Equal(("not read", "info"), (BlobCard.EgressDial(null).Big, BlobCard.EgressDial(null).Tone));
        Assert.DoesNotContain(card.Dials, d => d.Name == "Served from memory");
    }

    /// <summary>
    /// The dial's label says blob because its query reads the blob service: on 11/17 the card read 145.05 GB, the blob
    /// service 145.054 GB and the account 458.24 GB (blob plus file). The label and the service it names are held together,
    /// so one cannot change without the other.
    /// </summary>
    [Fact]
    public void The_egress_dial_s_label_is_pinned_to_the_service_its_query_reads()
    {
        string source = File.ReadAllText(Path.Combine(Repo.Root(), "api", "TheYard.Api", "Features", "Admin", "Cloud", "StorageSource.cs"));

        Assert.Equal("blobServices/default", BlobCard.EgressService);
        Assert.Contains("string service = $\"{account.Id}/{BlobCard.EgressService}\";", source, StringComparison.Ordinal);
        Assert.Contains("TotalsAsync(service, \"Egress\"", source, StringComparison.Ordinal);
        Assert.StartsWith("Blob ", BlobCard.EgressDial(1).Name, StringComparison.Ordinal);
    }

    /// <summary>
    /// The readout says what the host keeps of the pictures, the blog slice's own cap, where it used to say the cache
    /// was not built yet, after the pictures had shipped with it.
    /// </summary>
    [Fact]
    public void The_blob_card_names_the_hosts_picture_cache_at_the_blog_slices_own_cap()
    {
        var card = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none" }), new BlobLines(1e9, 1.8e9));

        Assert.Equal(TheYard.Api.Features.Blog.CachedBlogImages.MaxBytes, BlobCard.HostCacheMegabytes * 1024 * 1024);
        Assert.Equal("32 MB of the host's memory, a picture kept a day once it is asked for", card.Readout.Lines.Single(l => l.Label == "Cache in the host").Value);
        Assert.DoesNotContain(card.Readout.Lines, line => line.Value.Contains("not built yet", StringComparison.Ordinal));
        Assert.DoesNotContain(card.Rows.SelectMany(row => row.Detail), detail => detail.Text.Contains("serves no picture", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(79.9, "info")]
    [InlineData(80, "info")]
    [InlineData(99.9, "info")]
    [InlineData(132.28, "info")]
    public void The_blob_egress_dial_is_blue_at_any_reading_because_it_is_not_graded_on_this_card(double gb, string tone) =>
        Assert.Equal(tone, BlobCard.EgressDial(gb * 1e9).Tone);

    [Theory]
    [InlineData(2_500, "No", "good")]
    [InlineData(7_000, "No", "good")]
    [InlineData(7_020, "Yes", "warning")]
    [InlineData(9_000, "Yes", "warning")]
    [InlineData(19_980, "Yes", "warning")]
    [InlineData(20_000, "Yes", "alarm")]
    public void Walking_is_judged_in_listings_an_hour_against_money_and_the_alert_s_line(double listingsAnHour, string answer, string tone)
    {
        // 25 October 17:5x: 2,502 listings in an hour while the laptop's queue runner shipped, a quiet hour of 0 every
        // night, and the card amber. A busy hour that costs pennies is not a walker.
        var auth = new Dictionary<string, double> { ["SAS"] = 1_569, ["AccountKey"] = 3_594 };
        var walked = ShareCard.Walking(Inputs(3 * listingsAnHour / 60, ShareFacts()), 20_000, auth);

        Assert.Equal((answer, tone), (walked.Answer, walked.Tone));
        Assert.Contains("amber over 7,000 an hour", walked.Detail[0].Text, StringComparison.Ordinal);
        Assert.Contains("this clock hour the account key (the job hunt's Function) 3,594 · SAS (the laptop's mount and the chats) 1,569 transactions", walked.Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_row_and_line_on_both_storage_cards_names_its_source()
    {
        var share = ShareCard.View(Inputs(100, ShareFacts()));
        var blob = BlobCard.View(Inputs(100, new Dictionary<string, string?> { ["public_access"] = "none" }), new BlobLines(1e9, 1.8e9));

        foreach (var card in new[] { share, blob })
        {
            Assert.All(card.Rows, row => Assert.False(string.IsNullOrEmpty(row.Source), $"{card.Title}: {row.Key} names no source"));
            Assert.All(card.Readout.Lines, line => Assert.False(string.IsNullOrEmpty(line.Source), $"{card.Title}: {line.Label} names no source"));
        }
    }

    [Fact]
    public void The_blob_service_says_no_pictures_yet_and_is_red_when_anything_is_public()
    {
        var lines = new BlobLines(1e9, 1.8e9);
        var quiet = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none", ["container_count"] = "1" }), lines);
        Assert.Equal("no pictures yet", quiet.Rows.Single(r => r.Key == "last").Answer);
        Assert.Equal("none yet", quiet.Dials[0].Big);
        Assert.Equal("info", quiet.Rows.Single(r => r.Key == "in").Tone);

        var open = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "a container allows it", ["container_count"] = "1" }), lines);
        Assert.Equal("alarm", open.Rows.Single(r => r.Key == "in").Tone);
        Assert.Equal("alarm", open.Readout.Lines.Single(l => l.Label == "Public access").Tone);

        var many = BlobCard.View(Inputs(1, new Dictionary<string, string?> { ["public_access"] = "none", ["pictures_bytes"] = "28400000", ["pictures_count"] = "41" }), lines);
        Assert.Equal("28.4 MB", many.Dials[0].Big);
        Assert.Equal("good", many.Dials[0].Tone);
    }

    [Fact]
    public void A_series_is_one_fact_an_hour_a_value_and_reads_back_as_days()
    {
        var points = new Dictionary<DateTimeOffset, double> { [Noon.AddHours(-2)] = 5, [Noon] = 7 };

        var back = Series.Decode(Series.Encode(points));

        Assert.Equal([(Noon.AddHours(-2), 5d), (Noon, 7d)], back);
        Assert.Equal(12, Series.Daily(back).Single().Value);
        Assert.Equal(5, Series.Percentile([5, 7, 9], 5));
        Assert.Empty(Series.Decode(""));
    }

    [Fact]
    public void The_monitor_answer_split_by_api_becomes_the_table_by_the_hour_and_yesterday()
    {
        string json = """
            {"value":[{"name":{"value":"Transactions"},"timeseries":[
              {"metadatavalues":[{"name":{"value":"apiname"},"value":"ListFiles"}],"data":[{"timeStamp":"2026-10-23T12:00:00Z","total":100},{"timeStamp":"2026-10-24T14:00:00Z","total":40},{"timeStamp":"2026-10-24T15:00:00Z","total":7}]},
              {"metadatavalues":[{"name":{"value":"apiname"},"value":"GetFile"}],"data":[{"timeStamp":"2026-10-24T14:30:00Z","total":3}]}]}]}
            """;
        using var answer = JsonDocument.Parse(json);

        var split = Series.Split(answer.RootElement);
        string rows = ShareKeeping.ApiRows(split, new DateTimeOffset(2026, 10, 24, 0, 0, 0, TimeSpan.Zero), Noon);

        Assert.Equal("ListFiles\t40\t100\nGetFile\t3\t0", rows);
    }

    [Fact]
    public void A_container_listing_is_its_count_its_bytes_and_its_newest_three()
    {
        string xml = """
            <?xml version="1.0" encoding="utf-8"?><EnumerationResults><Blobs>
            <Blob><Name>a.webp</Name><Properties><Last-Modified>Sat, 24 Oct 2026 14:12:00 GMT</Last-Modified><Content-Length>212000</Content-Length></Properties></Blob>
            <Blob><Name>b.webp</Name><Properties><Last-Modified>Sat, 24 Oct 2026 14:13:00 GMT</Last-Modified><Content-Length>198000</Content-Length></Properties></Blob>
            </Blobs></EnumerationResults>
            """;

        var listing = BlobListing.Parse("blog", xml);

        Assert.Equal((2, 410_000L), (listing.Blobs, listing.Bytes));
        Assert.Equal("b.webp", listing.Newest[0].Name);
    }
}
