using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TheYard.Application.Features.Visitors;

namespace TheYard.Tests;

/// <summary>
/// A background loop that lets an exception out takes the site down with it: the host's default is to stop when a
/// BackgroundService faults, and from .NET 11 the process then exits with an error, so one store that throws on a
/// write would end the container (ADR: Moving to .NET 11 in four ships, G4). ActivityCollector writes every request's
/// hit to a store that can be down, so it is held here with a keeper and a visitors' store that both throw on every
/// call; and the booted host is held to no faulted loop and no failed start among everything it runs.
/// </summary>
public sealed class HostedServiceFaultTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_store_that_throws_never_escapes_the_activity_collector()
    {
        var collector = new ActivityCollector(
            new Dictionary<string, IActivityStore>(StringComparer.Ordinal) { ["sql"] = new ThrowingActivityStore() },
            "sql", NullLogger<ActivityCollector>.Instance, new ThrowingVisitorStore());
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        await collector.StartAsync(stop.Token);
        // Five hundred hits is the collector's drain mark, so the loop wakes and writes now, into the two stores that
        // throw, rather than after its five-second interval.
        for (int i = 0; i < 500; i++)
        {
            collector.Offer(new ActivityHit(At, "t1", "203.0.113.x", "/", "sql", false) { Person = "a" });
        }
        while (collector.Counters.FailedBatches == 0 && !stop.IsCancellationRequested)
        {
            await Task.Delay(20, stop.Token);
        }

        // The batch failed and the loop is still running: the throw stayed inside it.
        Assert.Equal(1L, collector.Counters.FailedBatches);
        Assert.NotNull(collector.ExecuteTask);
        Assert.False(collector.ExecuteTask.IsCompleted, collector.ExecuteTask.Exception?.ToString());
        await collector.StopAsync(stop.Token);
        Assert.True(collector.ExecuteTask.IsCompletedSuccessfully, collector.ExecuteTask.Exception?.ToString());
    }

    [Fact]
    public void No_hosted_service_in_the_booted_host_has_faulted()
    {
        // Reading the services boots the host, so every hosted service's start has run by the next line; a start that
        // threw would have failed it here.
        var hosted = factory.Services.GetServices<IHostedService>().ToList();

        Assert.Contains(hosted, service => service is ActivityCollector);
        var faulted = hosted.OfType<BackgroundService>()
            .Where(service => service.ExecuteTask is { IsFaulted: true })
            .Select(service => $"{service.GetType().Name}: {service.ExecuteTask!.Exception!.GetBaseException().Message}")
            .ToList();
        Assert.Empty(faulted);
    }

    /// <summary>A keeper whose every call throws before it returns a task, the harshest way a store can fail.</summary>
    private sealed class ThrowingActivityStore : IActivityStore
    {
        public Task<ActivityAvailability> AvailabilityAsync(CancellationToken cancellation) => throw new InvalidOperationException("the store is down");

        public Task RecordAsync(IReadOnlyList<ActivityHit> hits, CancellationToken cancellation) => throw new InvalidOperationException("the store is down");

        public Task<IReadOnlyList<ActivityHour>> HoursAsync(DateTimeOffset since, CancellationToken cancellation) => throw new InvalidOperationException("the store is down");

        public Task<IReadOnlyList<ActivityVisitor>> VisitorsAsync(DateTimeOffset since, CancellationToken cancellation) => throw new InvalidOperationException("the store is down");
    }

    /// <summary>A visitors' store whose every call throws, the second write the collector makes per batch.</summary>
    private sealed class ThrowingVisitorStore : IVisitorStore
    {
        public string Source => "a store that is down";

        public Task<bool> AvailableAsync(CancellationToken cancellation) => throw new InvalidOperationException("the store is down");

        public Task<VisitorTally> TallyAsync(string since, CancellationToken cancellation) => throw new InvalidOperationException("the store is down");

        public Task KeepAsync(IReadOnlyList<VisitorSighting> sightings, CancellationToken cancellation) => throw new InvalidOperationException("the store is down");
    }
}
