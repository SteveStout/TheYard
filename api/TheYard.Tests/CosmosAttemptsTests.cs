using System.Text.Json;
using Microsoft.Azure.Cosmos;

namespace TheYard.Tests;

/// <summary>
/// A point operation slower than 150 ms keeps a short account of where its time went, read off the SDK's diagnostics:
/// how many attempts, how many were answered 429 and retried, how long each took, whether one waited for a connection
/// to open (ADR-102, the addendum on one sample of a hundred). The store log is a public page, so the account is numbers
/// and a flag: the diagnostics' addresses, activity ids, session tokens and the document's id never reach it.
/// </summary>
public class CosmosAttemptsTests
{
    private const string DocumentId = "e7110b4a-b07b-4c43-aa1a-ffc435b379e6-11f63";
    private const string ActivityId = "6f1c2d3e-4b5a-4c6d-8e7f-90a1b2c3d4e5";

    /// <summary>One direct-mode attempt as the SDK writes it, with every field that names a place, a call or a document.</summary>
    private static string Direct(double ms, string status, string connectionInit) => $$$$"""
        {"name":"Microsoft.Azure.Documents.ServerStoreModel Transport Request","duration in milliseconds":{{{{ms}}}},"data":{"Client Side Request Stats":{
          "Id":"AggregatedClientSideRequestStatistics",
          "ContactedReplicas":[{"Count":1,"Uri":"rntbd://cdb-ms-prod-westus2-fd40.documents.azure.com:14364/apps/a/services/b/partitions/c/replicas/d/"}],
          "RegionsContacted":["https://cosmos-theyard-ss-westus2.documents.azure.com/"],
          "FailedReplicas":[],
          "AddressResolutionStatistics":[{"StartTimeUTC":"2026-12-30T12:33:00.0000000Z","EndTimeUTC":"2026-12-30T12:33:00.0300000Z","TargetEndpoint":"https://cosmos-theyard-ss-westus2.documents.azure.com/addresses/?$resolveFor=dbs%2fyard%2fcolls%2fcatalogue%2fdocs%2f{{{{DocumentId}}}}"}],
          "StoreResponseStatistics":[{"ResponseTimeUTC":"2026-12-30T12:33:00.2000000Z","DurationInMs":{{{{ms}}}},"ResourceType":"Document","OperationType":"Read",
            "LocationEndpoint":"https://cosmos-theyard-ss-westus2.documents.azure.com/",
            "StoreResult":{"ActivityId":"{{{{ActivityId}}}}","StatusCode":"{{{{status}}}}","SubStatusCode":"Unknown","LSN":118,"PartitionKeyRangeId":"0","SessionToken":"0:-1#118",
              "StorePhysicalAddress":"rntbd://10.0.0.4:14364/apps/a/services/b/partitions/c/replicas/d/","RequestCharge":1,"BELatencyInMs":"0.31",
              "transportRequestTimeline":{"requestTimeline":[{"event": "Created", "startTimeUtc": "2026-12-30T12:33:00.0000000Z", "durationInMs": 0.01},{"event": "ChannelAcquisitionStarted", "startTimeUtc": "2026-12-30T12:33:00.0000000Z", "durationInMs": 12.5},{"event": "Transit Time", "startTimeUtc": "2026-12-30T12:33:00.0100000Z", "durationInMs": 30}],
                "serviceEndpointStats":{"inflightRequests":1,"openConnections":1},"connectionStats":{"waitforConnectionInit":"{{{{connectionInit}}}}","callsPendingReceive":0,"lastSendAttempt":"2026-12-30T12:32:59.0000000Z"}},
              "TransportException":null}}]}}}
        """;

    /// <summary>A read that was throttled twice, the second time after a new connection opened, then answered.</summary>
    private static readonly string ThrottledTwice = $$$$"""
        {"Summary":{"DirectCalls":{"(429, 3200)":2,"(200, 0)":1},"GatewayCalls":{"(200, 0)":1}},"name":"ReadItemAsync","start datetime":"2026-12-30T12:33:00.000Z","duration in milliseconds":412.3,
         "data":{"Client Configuration":{"Client Created Time Utc":"2026-12-30T08:00:00Z","MachineId":"vmId:0f6c0d9e-1111-2222-3333-444455556666","User Agent":"cosmos-netstandard-sdk/3.64.0|TheYard"}},
         "children":[{"name":"Microsoft.Azure.Cosmos.Handlers.RetryHandler","children":[
           {{{{Direct(41.6, "TooManyRequests", "False")}}}},
           {{{{Direct(160.4, "TooManyRequests", "True")}}}},
           {{{{Direct(38.2, "Ok", "False")}}}}]}]}
        """;

    /// <summary>The emulator answers in gateway mode: its attempts are HTTP calls, each with its own address and activity id.</summary>
    private static readonly string Gateway = $$$$"""
        {"name":"ReadItemAsync","duration in milliseconds":190,"children":[{"name":"Gateway","data":{"Client Side Request Stats":{"HttpResponseStats":[
          {"StartTimeUTC":"2026-12-30T12:33:00.0000000Z","DurationInMs":20,"RequestUri":"https://127.0.0.1:8081/dbs/yard/colls/pkranges","ResourceType":"PartitionKeyRange","HttpMethod":"GET","ActivityId":"{{{{ActivityId}}}}","StatusCode":"OK"},
          {"StartTimeUTC":"2026-12-30T12:33:00.0200000Z","DurationInMs":151.7,"RequestUri":"https://127.0.0.1:8081/dbs/yard/colls/catalogue/docs/{{{{DocumentId}}}}","ResourceType":"Document","HttpMethod":"GET","ActivityId":"{{{{ActivityId}}}}","StatusCode":429},
          {"StartTimeUTC":"2026-12-30T12:33:00.1800000Z","EndTimeUTC":"2026-12-30T12:33:00.1950000Z","RequestUri":"https://127.0.0.1:8081/dbs/yard/colls/catalogue/docs/{{{{DocumentId}}}}","ResourceType":"Document","HttpMethod":"GET","ActivityId":"{{{{ActivityId}}}}","StatusCode":"OK"}]}}}]}
        """;

    /// <summary>Diagnostics as the SDK hands them over, its text the trace above.</summary>
    private sealed class Written(string json) : CosmosDiagnostics
    {
        public override TimeSpan GetClientElapsedTime() => TimeSpan.FromMilliseconds(400);

        public override IReadOnlyList<(string regionName, Uri uri)> GetContactedRegions() => [("West US 2", new Uri("https://cosmos-theyard-ss-westus2.documents.azure.com/"))];

        public override string ToString() => json;
    }

    // #region cosmos-attempts-tests
    [Fact]
    public void A_throttled_read_says_three_attempts_two_retried_on_429_their_times_and_the_connection_it_opened()
    {
        var attempts = CosmosAttempts.Read(ThrottledTwice);

        Assert.NotNull(attempts);
        Assert.Equal((3, 2, true), (attempts.Attempts, attempts.Throttled, attempts.ConnectionOpened));
        Assert.Equal([42L, 160L, 38L], attempts.AttemptMs);
    }

    [Fact]
    public void A_gateway_read_counts_its_document_calls_and_not_the_metadata_beside_them()
    {
        var attempts = CosmosAttempts.Read(Gateway);

        Assert.NotNull(attempts);
        Assert.Equal((2, 1, false), (attempts.Attempts, attempts.Throttled, attempts.ConnectionOpened));
        Assert.Equal([152L, 15L], attempts.AttemptMs);
    }

    [Fact]
    public void Only_a_point_operation_past_a_hundred_and_fifty_milliseconds_is_explained()
    {
        var diagnostics = new Written(ThrottledTwice);

        Assert.Equal(150, CosmosAttempts.SlowMs);
        Assert.NotNull(CosmosAttempts.For(StoreOperationKind.PointRead, TimeSpan.FromMilliseconds(151), diagnostics));
        Assert.NotNull(CosmosAttempts.For(StoreOperationKind.PointWrite, TimeSpan.FromMilliseconds(400), diagnostics));
        Assert.NotNull(CosmosAttempts.For(StoreOperationKind.PointDelete, TimeSpan.FromMilliseconds(400), diagnostics));
        Assert.Null(CosmosAttempts.For(StoreOperationKind.PointRead, TimeSpan.FromMilliseconds(150), diagnostics));
        Assert.Null(CosmosAttempts.For(StoreOperationKind.Query, TimeSpan.FromMilliseconds(4_000), diagnostics));
        Assert.Null(CosmosAttempts.For(StoreOperationKind.PointRead, TimeSpan.FromMilliseconds(400), null));
        // Diagnostics the SDK writes in a shape this does not know say nothing rather than a guess.
        Assert.Null(CosmosAttempts.Read("not json"));
        Assert.Null(CosmosAttempts.Read("""{"name":"ReadItemAsync"}"""));
    }

    [Fact]
    public void The_public_store_log_carries_no_address_id_token_or_value_from_the_diagnostics()
    {
        var log = new StoreRingBuffer(10);
        var operation = new StoreOperation(DateTimeOffset.UnixEpoch, "catalogue", StoreOperationKind.PointRead, "ReadMany: 1 ReadItem", [], "pinned to the make", 1, 1, 412, "200", null, null,
            CosmosAttempts.For(StoreOperationKind.PointRead, TimeSpan.FromMilliseconds(412), new Written(ThrottledTwice)));
        log.Record(operation);

        string kept = JsonSerializer.Serialize(Assert.Single(log.Snapshot()), KeptRingWriter.Wire);

        using (var entry = JsonDocument.Parse(kept))
        {
            var diagnosis = entry.RootElement.GetProperty("diagnosis");
            Assert.Equal("attempts,retried_429,attempt_ms,connection_opened", string.Join(",", diagnosis.EnumerateObject().Select(field => field.Name)));
        }

        foreach (string secret in new[] { "http", "rntbd", "documents.azure.com", "westus", "10.0.0.4", "127.0.0.1", ActivityId, DocumentId, "0:-1#118", "vmId", "TheYard|", "addresses" })
        {
            Assert.DoesNotContain(secret, kept, StringComparison.OrdinalIgnoreCase);
        }
        // A fast or unexplained operation keeps the wire it always had: no field at all.
        string plain = JsonSerializer.Serialize(operation with { Diagnosis = null }, KeptRingWriter.Wire);
        Assert.DoesNotContain("diagnosis", plain, StringComparison.Ordinal);
    }
    // #endregion cosmos-attempts-tests
}
