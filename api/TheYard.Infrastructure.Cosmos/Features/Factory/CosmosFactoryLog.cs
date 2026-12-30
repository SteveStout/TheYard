using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;
using Microsoft.Azure.Cosmos;
using TheYard.Application.Features.Factory;
using TheYard.Application.Shared.History;
using TheYard.Domain.Features.Factory;
using TheYard.Infrastructure.Cosmos.Shared.Stores;

namespace TheYard.Infrastructure.Cosmos.Features.Factory;

/// <summary>
/// The factory page's lanes in the document store (ADR: The software factory is a page of its own): in the plan
/// container beside the usage documents, one document per public lane attempt under its opaque key and one for the
/// newest reading, every one in a single partition of their own so a lane's copy is always replaced, never doubled
/// in another day's. Their kinds keep the plan's minutes and the usage documents from ever meeting them, and each
/// keeps itself a year. No new container and no new Azure resource.
/// </summary>
/// <param name="store">The document store.</param>
public sealed class CosmosFactoryLog(CosmosStore store) : IFactoryLog
{
    /// <summary>The partition every factory document is kept in.</summary>
    public const string Partition = "factory";

    /// <summary>The kinds of a lane's document and of the reading's.</summary>
    public const string LaneKind = "factory-lane", ReadingKind = "factory-reading";

    private readonly Container _container = store.ContainerNamed(Containers.Plan);
    private PlanHistoryAvailability? _availability;

    /// <inheritdoc/>
    public async Task<PlanHistoryAvailability> AvailabilityAsync(CancellationToken cancellation)
    {
        if (_availability is { Available: true })
        {
            return _availability;
        }
        try
        {
            var response = await _container.ReadContainerAsync(cancellationToken: cancellation);
            return _availability = response.Resource.PartitionKeyPath == "/day"
                ? new PlanHistoryAvailability(true, "kept in Cosmos DB")
                : new PlanHistoryAvailability(false, $"the {Containers.Plan} container is partitioned on {response.Resource.PartitionKeyPath} and the code was written for /day");
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return _availability = new PlanHistoryAvailability(false, $"the {Containers.Plan} container is not there yet; apply infra/cosmos/{Containers.Plan}.json");
        }
        catch (Exception ex)
        {
            return _availability = new PlanHistoryAvailability(false, $"the store could not be asked: {ex.GetType().Name}");
        }
    }

    /// <inheritdoc/>
    public async Task KeepAsync(IReadOnlyList<FactoryLane> lanes, FactoryReading reading, CancellationToken cancellation)
    {
        if (!(await AvailabilityAsync(cancellation)).Available)
        {
            return;
        }
        var partition = new PartitionKey(Partition);
        foreach (var lane in lanes)
        {
            var document = new LaneDocument { Id = LaneKind + ":" + lane.Key, Seen = Stamp(lane.SeenAt), Lane = lane };
            await _container.UpsertItemAsync(document, partition, cancellationToken: cancellation);
        }
        await _container.UpsertItemAsync(new ReadingDocument { Seen = Stamp(reading.At), Reading = reading }, partition, cancellationToken: cancellation);
    }

    /// <inheritdoc/>
    public async Task<(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes)> ReadAsync(DateTimeOffset since, CancellationToken cancellation)
    {
        if (!(await AvailabilityAsync(cancellation)).Available)
        {
            return (null, []);
        }
        var options = new QueryRequestOptions { PartitionKey = new PartitionKey(Partition) };
        var lanes = new List<FactoryLane>();
        var definition = new QueryDefinition("SELECT * FROM c WHERE c.kind = @kind AND c.seen >= @seen")
            .WithParameter("@kind", LaneKind)
            .WithParameter("@seen", Stamp(since));
        using (var feed = _container.GetItemQueryIterator<LaneDocument>(definition, requestOptions: options))
        {
            while (feed.HasMoreResults)
            {
                lanes.AddRange((await feed.ReadNextAsync(cancellation)).Select(document => document.Lane));
            }
        }
        FactoryReading? reading = null;
        try
        {
            reading = (await _container.ReadItemAsync<ReadingDocument>(ReadingKind, new PartitionKey(Partition), cancellationToken: cancellation)).Resource.Reading;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            reading = null;
        }
        return (reading, lanes);
    }

    /// <summary>A moment as the documents compare it: round-trip text, UTC.</summary>
    /// <param name="at">The moment.</param>
    private static string Stamp(DateTimeOffset at) => at.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    /// <summary>One public lane attempt.</summary>
    private sealed class LaneDocument
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("kind")] public string Kind { get; set; } = LaneKind;
        [JsonPropertyName("ttl")] public int Ttl { get; set; } = Containers.NightlyRunSeconds;
        [JsonPropertyName("day")] public string Day { get; set; } = Partition;
        [JsonPropertyName("seen")] public string Seen { get; set; } = "";
        [JsonPropertyName("lane")] public FactoryLane Lane { get; set; } = null!;
    }

    /// <summary>The newest reading of the box.</summary>
    private sealed class ReadingDocument
    {
        [JsonPropertyName("id")] public string Id { get; set; } = ReadingKind;
        [JsonPropertyName("kind")] public string Kind { get; set; } = ReadingKind;
        [JsonPropertyName("ttl")] public int Ttl { get; set; } = Containers.NightlyRunSeconds;
        [JsonPropertyName("day")] public string Day { get; set; } = Partition;
        [JsonPropertyName("seen")] public string Seen { get; set; } = "";
        [JsonPropertyName("reading")] public FactoryReading Reading { get; set; } = null!;
    }
}
