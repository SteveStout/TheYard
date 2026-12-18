// The one reader the resource cards' route answers from (ADR: One frame for every resource): a
// card's window from its keep, the month for the dials cached ten minutes, and a live read first
// only when the newest kept reading is stale and this is the recording site. An hourly card whose
// keep is not there yet draws from the hour the recorder holds. A view already built answers the
// request, and a newer one is built behind it, so Azure is asked off the request's path; only the
// first read of a window, with nothing built yet, waits for its build.
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Api.Features.Admin.Cloud;

// #region cloud-reader
/// <summary>
/// One card's window from its keep, kept built per card and window, with a live read first
/// when the newest kept minute is more than a minute past its end and this is the recording site.
/// </summary>
public sealed class CloudReader(IReadOnlyList<(ResourceCard Card, IResourceHistory History)> cards, CloudRecorder? recorder, Func<string, CancellationToken, Task<double?>> cost, TimeProvider clock, string recordingSite = "the recording site", NightlyProcesses? processes = null, CancellationToken stopping = default, Func<CancellationToken, Task<double?>>? forecast = null) : ICloudCards
{
    private readonly object _gate = new();

    /// <summary>Each card's windows as built, answered at once while under two minutes old and built again behind the request.</summary>
    public KeptViews<CloudReport> Views { get; } = new("Cloud cards", clock, stopping);

    /// <summary>When each unkept card's source was last asked live, so past its hour it is asked once a minute, not on every poll.</summary>
    private readonly Dictionary<string, DateTimeOffset> _asked = new(StringComparer.Ordinal);

    /// <summary>
    /// The thirty days at five minutes, per card, kept ten minutes: it is the heaviest query a card
    /// asks, its 95th and peak move slowly, and every card shares one document store allowance.
    /// </summary>
    private readonly Dictionary<string, MonthKeep<ResourceBucket>> _month = new(StringComparer.Ordinal);

    /// <summary>True, and the time noted, when an unkept card's source was last asked a minute or more ago.</summary>
    /// <param name="key">The card.</param>
    /// <param name="now">The reader's clock.</param>
    public bool Due(string key, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (_asked.TryGetValue(key, out var asked) && now - asked < TimeSpan.FromMinutes(1))
            {
                return false;
            }
            _asked[key] = now;
            return true;
        }
    }

    /// <summary>Whether a card by this key exists.</summary>
    public bool Knows(string key) => cards.Any(entry => entry.Card.Key == key);

    /// <summary>The window's view from <see cref="Views"/>: a built one under two minutes old at once, with its next built behind it past a minute; else a build the request waits on.</summary>
    public Task<CloudReport> ReadAsync(string key, string? window, CancellationToken cancellation)
    {
        _ = cards.Single(entry => entry.Card.Key == key);
        string slot = key + ":" + (MachineWindows.Parse(window) ?? MachineWindows.Parse("24h")!.Value).Name;
        return Views.ReadAsync(slot, build => BuildAsync(key, window, build), cancellation);
    }

    /// <summary>The window built from the keep now, a live read first when the kept minute is stale.</summary>
    private async Task<CloudReport> BuildAsync(string key, string? window, CancellationToken cancellation)
    {
        var (card, history) = cards.Single(entry => entry.Card.Key == key);
        var (length, grain, name) = MachineWindows.Parse(window) ?? MachineWindows.Parse("24h")!.Value;
        var now = clock.GetUtcNow();
        var availability = await history.AvailabilityAsync(cancellation);
        var lastHour = await history.NewestAsync(60, cancellation);
        // A card with no keep yet is read live, minute card or hourly: the recorder holds its newest hour.
        bool stale = availability.Available
            ? lastHour.Count == 0 || now - lastHour[^1].At > card.Stale
            : recorder?.LiveHour(key) is not { } held || now - held.At > TimeSpan.FromMinutes(61);
        if (recorder is not null && stale && (availability.Available || Due(key, now)))
        {
            try
            {
                await recorder.RecordOnceAsync(key, cancellation);
                lastHour = await history.NewestAsync(60, cancellation);
            }
            catch (Exception) when (!cancellation.IsCancellationRequested)
            {
                // Any failed live read, Azure's or Netlify's, is the recorder's gap, never this route's 500: a client
                // that timed out throws an OperationCanceledException too, so only the request's own cancellation passes.
                // The card answers from what is kept; the readout's live-read line says how old it is.
            }
        }
        var hours = await history.HoursAsync(now - length, cancellation);
        if (!availability.Available && hours.Count == 0 && recorder?.LiveHour(key) is { } live)
        {
            hours = [live];
        }
        var view = CardFrame.Complete(card.View(new ResourceCardInputs(
            name,
            length,
            now,
            availability,
            lastHour,
            await history.BucketsAsync(now - length, grain, card.Readings, cancellation),
            await MonthAsync(key, history, card.Readings, now, cancellation),
            hours,
            await cost(card.ResourceName, cancellation),
            recordingSite,
            await CostLinesAsync(card, cancellation),
            await ForecastAsync(cancellation))), card.SpecSource, card.Hourly);
        view = CardEvidence.Attach(view, key);
        if (processes is not null && key == "nightly")
        {
            try
            {
                view = await processes.EnrichAsync(view, cancellation);
            }
            catch (Exception) when (!cancellation.IsCancellationRequested)
            {
                // A workspace or a health route that fails costs the card its two added slots, never the card.
            }
        }
        return view;
    }

    /// <summary>The subscription's month forecast, which the cost dials' red line reads; null when none is wired or the bill cannot be read, never a failed card.</summary>
    private async Task<double?> ForecastAsync(CancellationToken cancellation)
    {
        if (forecast is null)
        {
            return null;
        }
        try
        {
            return await forecast(cancellation);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // A bill that cannot be read costs the cost dials their red line, never the card.
            return null;
        }
    }

    /// <summary>Each of a card's bill names with its month to date, read through the same cost function; null for a card with one line.</summary>
    private async Task<IReadOnlyDictionary<string, double?>?> CostLinesAsync(ResourceCard card, CancellationToken cancellation)
    {
        if (card.CostNames is not { } names)
        {
            return null;
        }
        var lines = new Dictionary<string, double?>(StringComparer.Ordinal);
        foreach (string name in names)
        {
            lines[name] = await cost(name, cancellation);
        }
        return lines;
    }

    private Task<IReadOnlyList<ResourceBucket>> MonthAsync(string key, IResourceHistory history, IReadOnlyList<string> readings, DateTimeOffset now, CancellationToken cancellation)
    {
        MonthKeep<ResourceBucket> month;
        lock (_gate)
        {
            if (!_month.TryGetValue(key, out month!))
            {
                month = _month[key] = new MonthKeep<ResourceBucket>(bucket => bucket.At);
            }
        }
        return month.ReadAsync(now, (since, read) => history.BucketsAsync(since, MachineGrain.FiveMinutes, readings, read), cancellation);
    }
}
// #endregion cloud-reader
