using System.Text.RegularExpressions;

namespace TheYard.Application.Features.Admin.Foreman;

// #region foreman-tools
/// <summary>
/// Port: what the agent's four tools read, read only (ADR: The Foreman gets a model). Each answers plain text, or null
/// when there is nothing by that name; none writes, and none hands out a key, a connection string or a visitor's row.
/// </summary>
public interface IForemanSources
{
    /// <summary>One card's 24 hour report as text, or null when no card has the key.</summary>
    /// <param name="key">A card the Foreman reads.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    Task<string?> CardAsync(string key, CancellationToken cancellation);

    /// <summary>The failures the incidents reader kept in the window, a row a line.</summary>
    /// <param name="window">How far back.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    Task<string> FailuresAsync(TimeSpan window, CancellationToken cancellation);

    /// <summary>A decision record or an incident from the build's docs folder, or null when it is not there.</summary>
    /// <param name="number">ADR-nnn or INC-nnn.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    Task<string?> RecordAsync(string number, CancellationToken cancellation);

    /// <summary>A named region of a file under the roots the live samples may read, or null when it is not there.</summary>
    /// <param name="path">The file, relative to the repository's root.</param>
    /// <param name="region">The region's name.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    Task<string?> SourceAsync(string path, string region, CancellationToken cancellation);
}

/// <summary>One tool call as the check reads it: which tool, what it was asked, and what it answered.</summary>
/// <param name="Tool">ReadCard, ReadFailures, ReadRecord or ReadSource.</param>
/// <param name="Argument">What it was asked, as one string.</param>
/// <param name="Text">What it answered, capped.</param>
/// <param name="Found">False when it refused or found nothing.</param>
/// <param name="Ms">How long it took.</param>
public sealed record ForemanToolCall(string Tool, string Argument, string Text, bool Found, long Ms);

/// <summary>
/// The four tools for one run: each checks its argument, reads through the port, caps the answer at 6,000 characters
/// and logs the call, and every call past the eighth is refused with a sentence the model can read. The log is what
/// the check resolves a row against: a row is cited only when a tool handed it back this run.
/// </summary>
/// <param name="sources">What the tools read.</param>
/// <param name="cards">The card keys the night may read.</param>
/// <param name="clock">The clock a call is timed on.</param>
public sealed partial class ForemanToolbox(IForemanSources sources, IReadOnlyCollection<string> cards, TimeProvider clock)
{
    private readonly List<ForemanToolCall> _calls = [];
    private readonly Lock _gate = new();

    /// <summary>Every call this run, in order.</summary>
    public IReadOnlyList<ForemanToolCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    /// <summary>ReadCard(key): one card's 24 hour report.</summary>
    /// <param name="key">The card's key.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    public Task<string> ReadCardAsync(string key, CancellationToken cancellation) =>
        CallAsync("ReadCard", key, async () => cards.Contains(key) ? await sources.CardAsync(key, cancellation) : null,
            $"No card has the key {key}. The keys are: {string.Join(", ", cards)}.", cancellation);

    /// <summary>ReadFailures(window): the failures kept in 1h, 24h or 7d.</summary>
    /// <param name="window">1h, 24h or 7d.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    public Task<string> ReadFailuresAsync(string window, CancellationToken cancellation) =>
        CallAsync("ReadFailures", window, async () => Window(window) is { } span ? await sources.FailuresAsync(span, cancellation) : null,
            "The window must be 1h, 24h or 7d.", cancellation);

    /// <summary>ReadRecord(number): ADR-nnn or INC-nnn.</summary>
    /// <param name="number">The record's number.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    public Task<string> ReadRecordAsync(string number, CancellationToken cancellation) =>
        CallAsync("ReadRecord", number, async () => RecordNumber().IsMatch(number) ? await sources.RecordAsync(number, cancellation) : null,
            $"No record {number}. A record is ADR-nnn or INC-nnn.", cancellation);

    /// <summary>ReadSource(path, region): a named region of a file under the allowed roots.</summary>
    /// <param name="path">The file, relative to the repository's root.</param>
    /// <param name="region">The region's name.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    public Task<string> ReadSourceAsync(string path, string region, CancellationToken cancellation) =>
        CallAsync("ReadSource", $"{path} {region}", () => sources.SourceAsync(path, region, cancellation),
            $"No region {region} in {path}, or the path is outside the roots this site may read.", cancellation);

    /// <summary>Turns a window's name into its span, or null for anything else.</summary>
    /// <param name="window">1h, 24h or 7d.</param>
    public static TimeSpan? Window(string window) => window switch
    {
        "1h" => TimeSpan.FromHours(1),
        "24h" => TimeSpan.FromDays(1),
        "7d" => TimeSpan.FromDays(7),
        _ => null,
    };

    private async Task<string> CallAsync(string tool, string argument, Func<Task<string?>> read, string refusal, CancellationToken cancellation)
    {
        lock (_gate)
        {
            if (_calls.Count >= ForemanCaps.ToolCalls)
            {
                return $"Refused: a run makes at most {ForemanCaps.ToolCalls} tool calls. Answer from what you have read.";
            }
        }
        cancellation.ThrowIfCancellationRequested();
        long started = clock.GetTimestamp();
        string? text = await read();
        bool found = text is not null;
        string answer = Cap(text ?? refusal);
        lock (_gate)
        {
            _calls.Add(new ForemanToolCall(tool, argument, answer, found, (long)clock.GetElapsedTime(started).TotalMilliseconds));
        }
        return answer;
    }

    private static string Cap(string text) => text.Length <= ForemanCaps.ToolCharacters ? text : text[..ForemanCaps.ToolCharacters];

    [GeneratedRegex(@"^(ADR|INC)-\d{3}$")]
    private static partial Regex RecordNumber();
}
// #endregion foreman-tools
