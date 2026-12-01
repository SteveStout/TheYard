using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheYard.Application.Features.Admin.Foreman;

/// <summary>One source a sentence cites, as the model wrote it.</summary>
/// <param name="Kind">card, row, record or file.</param>
/// <param name="Id">The card's key or title, the tool call, ADR-nnn or INC-nnn, or the file's path.</param>
/// <param name="Quote">The words it says the source holds.</param>
public sealed record ModelCitation(string Kind, string Id, string Quote);

/// <summary>One sentence as the model wrote it.</summary>
/// <param name="Text">The sentence.</param>
/// <param name="Citations">What it cites.</param>
public sealed record ModelClaim(string Text, IReadOnlyList<ModelCitation> Citations);

/// <summary>The model's answer, parsed.</summary>
/// <param name="Claims">Its sentences, in order.</param>
/// <param name="Confidence">high, medium or low, the model's own.</param>
public sealed record ModelAnswer(IReadOnlyList<ModelClaim> Claims, string Confidence);

/// <summary>One source a kept sentence cites, as the card draws its chip.</summary>
/// <param name="Kind">card, row, record or file.</param>
/// <param name="Label">What the chip reads after the kind.</param>
public sealed record ForemanCite(string Kind, string Label);

/// <summary>One kept sentence.</summary>
/// <param name="Ordinal">Its place in the model's answer, from 1.</param>
/// <param name="Text">The sentence.</param>
/// <param name="Citations">Its resolved sources.</param>
public sealed record ForemanClaim(int Ordinal, string Text, IReadOnlyList<ForemanCite> Citations);

/// <summary>What the check admitted: the sentences kept, the confidence code set, and what it dropped and why.</summary>
/// <param name="Confidence">high, medium or low, code's.</param>
/// <param name="SourcesChecked">Distinct resolved sources across the kept sentences.</param>
/// <param name="Dropped">Sentences dropped.</param>
/// <param name="Claims">The kept sentences, in the model's order.</param>
/// <param name="Reasons">Why each dropped sentence was dropped, or why the answer could not be read.</param>
public sealed record ForemanAdmitted(string Confidence, int SourcesChecked, int Dropped, IReadOnlyList<ForemanClaim> Claims, IReadOnlyList<string> Reasons);

// #region foreman-check
/// <summary>
/// The model proposes, code admits (ADR: The Foreman gets a model, after ADR-148's decision 5). A sentence is kept only
/// when at least one citation resolves, every citation's quote is found in what it names, every number in it appears in
/// a source it cites or in the night's readings, and it holds no address, no "@" and no markup. Confidence is code's.
/// What it cannot catch is a wrong inference between two true readings; that is what grades and the golden set are for.
/// </summary>
public static partial class ForemanCheck
{
    /// <summary>Reads the model's JSON, or null when it is not the shape the instructions ask for.</summary>
    /// <param name="text">The model's answer.</param>
    public static ModelAnswer? Parse(string text)
    {
        try
        {
            using var json = JsonDocument.Parse(Unfence(text));
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("claims", out var claims) || claims.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            var read = claims.EnumerateArray().Where(claim => claim.ValueKind == JsonValueKind.Object).Select(claim => new ModelClaim(
                Text(claim, "text"),
                claim.TryGetProperty("citations", out var cites) && cites.ValueKind == JsonValueKind.Array
                    ? [.. cites.EnumerateArray().Where(cite => cite.ValueKind == JsonValueKind.Object).Select(cite => new ModelCitation(Text(cite, "kind").ToLowerInvariant(), Text(cite, "id"), Text(cite, "quote")))]
                    : [])).ToList();
            return new ModelAnswer(read, Text(root, "confidence").ToLowerInvariant());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The records the answer cites that no tool read this run: the caller reads them before the check.</summary>
    /// <param name="answer">The parsed answer.</param>
    /// <param name="calls">The run's tool calls.</param>
    public static IReadOnlyList<string> RecordsToRead(ModelAnswer answer, IReadOnlyList<ForemanToolCall> calls) =>
        [.. answer.Claims.SelectMany(claim => claim.Citations).Where(cite => cite.Kind == "record").Select(cite => cite.Id.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal).Where(id => !calls.Any(call => call.Found && call.Tool == "ReadRecord" && call.Argument == id))];

    /// <summary>Admits what holds and drops the rest.</summary>
    /// <param name="answer">The parsed answer.</param>
    /// <param name="night">The night's readings: the cards, and the computed page's text.</param>
    /// <param name="calls">The run's tool calls.</param>
    /// <param name="records">Records read for the check, by number; a record missing here and from the calls does not exist.</param>
    public static ForemanAdmitted Admit(ModelAnswer answer, ForemanNight night, IReadOnlyList<ForemanToolCall> calls, IReadOnlyDictionary<string, string> records)
    {
        var kept = new List<ForemanClaim>();
        var sources = new HashSet<(string Kind, string Id)>();
        var reasons = new List<string>();
        var readings = Numbers(night.Text + " " + string.Join(" ", night.Cards.Select(Line))).ToHashSet(StringComparer.Ordinal);
        // Only a failure's own row, a line with columns, carries text a visitor wrote; the reader's sentences do not.
        var visitors = calls.Where(call => call.Found && call.Tool == "ReadFailures")
            .SelectMany(call => call.Text.Split('\n'))
            .Where(line => line.Contains(" | ", StringComparison.Ordinal) && !line.StartsWith("role | ", StringComparison.Ordinal))
            .Select(Words).ToList();
        foreach (var (claim, index) in answer.Claims.Select((claim, index) => (claim, index)))
        {
            string text = Collapse(claim.Text.Replace(" \u2014 ", ", ", StringComparison.Ordinal).Replace("\u2014", ", ", StringComparison.Ordinal));
            if (index >= ForemanCaps.Claims)
            {
                reasons.Add($"sentence {index + 1}: past the {ForemanCaps.Claims} an answer may hold");
                continue;
            }
            string? why = Refuse(text) ?? (visitors.Any(written => Repeats(Words(text), written)) ? "it repeats words a visitor can write" : null);
            var resolved = claim.Citations.Select(cite => (Cite: cite, Source: Resolve(cite, night, calls, records))).ToList();
            why ??= resolved.Count == 0 || resolved.All(item => item.Source is null) ? "no citation resolves" : null;
            why ??= resolved.FirstOrDefault(item => item.Source is not null && !Plain(item.Source.Value.Text).Contains(Plain(item.Cite.Quote), StringComparison.OrdinalIgnoreCase)) is { Cite: { } missed, Source: not null }
                ? $"the quote \"{missed.Quote}\" is not in {missed.Kind} {missed.Id}"
                : null;
            var held = resolved.Where(item => item.Source is not null).Select(item => item.Source!.Value).ToList();
            var cited = Numbers(string.Join(" ", held.Select(source => source.Text))).ToHashSet(StringComparer.Ordinal);
            why ??= Numbers(text).FirstOrDefault(number => !cited.Contains(number) && !readings.Contains(number)) is { } stray
                ? $"the figure {stray} is in no source it cites"
                : null;
            if (why is not null)
            {
                reasons.Add($"sentence {index + 1}: {why}");
                continue;
            }
            kept.Add(new ForemanClaim(index + 1, text, [.. held.Select(source => new ForemanCite(source.Kind, source.Label)).Distinct()]));
            sources.UnionWith(held.Select(source => (source.Kind, source.Key)));
        }
        int dropped = reasons.Count;
        int kinds = sources.Select(source => source.Kind).Distinct().Count();
        string confidence = sources.Count >= 3 && kinds >= 2 && dropped == 0 && answer.Confidence == "high" ? "high"
            : sources.Count >= 3 ? "medium"
            : "low";
        return new ForemanAdmitted(confidence, sources.Count, dropped, kept, reasons);
    }

    private static string? Refuse(string text) =>
        text.Length == 0 ? "it is empty"
        : text.Length > ForemanCaps.ClaimCharacters ? $"it runs past {ForemanCaps.ClaimCharacters} characters"
        : text.Contains('@') || Address().IsMatch(text) ? "it holds an address"
        : text.Contains('<') || text.Contains('>') || text.Contains('`') ? "it holds markup"
        : text.Contains('!') || text.Contains("Let's", StringComparison.OrdinalIgnoreCase) ? "it is not in the page's voice"
        : null;

    private readonly record struct Source(string Kind, string Key, string Label, string Text);

    private static Source? Resolve(ModelCitation cite, ForemanNight night, IReadOnlyList<ForemanToolCall> calls, IReadOnlyDictionary<string, string> records)
    {
        string id = Collapse(cite.Id);
        switch (cite.Kind)
        {
            case "card":
                var card = night.Cards.FirstOrDefault(card => string.Equals(card.Key, id, StringComparison.OrdinalIgnoreCase) || string.Equals(card.Title, id, StringComparison.OrdinalIgnoreCase));
                if (card is null)
                {
                    return null;
                }
                string read = string.Join(" ", calls.Where(call => call.Found && call.Tool == "ReadCard" && call.Argument == card.Key).Select(call => call.Text));
                return new Source("card", card.Key, card.Headline is null ? card.Title : $"{card.Title}, {card.Headline}", Line(card) + " " + read);
            case "row":
                var rows = calls.Where(call => call.Found && call.Tool is "ReadFailures" or "ReadCard").ToList();
                var named = rows.FirstOrDefault(call => string.Equals($"{call.Tool} {call.Argument}", id, StringComparison.OrdinalIgnoreCase))
                    ?? rows.FirstOrDefault(call => Plain(call.Text).Contains(Plain(cite.Quote), StringComparison.OrdinalIgnoreCase));
                return named is null || cite.Quote.Trim().Length == 0 ? null : new Source("row", $"{named.Tool} {named.Argument}", Collapse(cite.Quote), named.Text);
            case "record":
                string number = id.ToUpperInvariant();
                string? text = calls.FirstOrDefault(call => call.Found && call.Tool == "ReadRecord" && call.Argument == number)?.Text ?? records.GetValueOrDefault(number);
                return text is null ? null : new Source("record", number, RecordLabel(number, text), text);
            case "file":
                var file = calls.FirstOrDefault(call => call.Found && call.Tool == "ReadSource" && (call.Argument == id || call.Argument.StartsWith(id + " ", StringComparison.Ordinal)));
                return file is null ? null : new Source("file", file.Argument.Split(' ')[0], file.Argument.Split(' ')[0], file.Text);
            default:
                return null;
        }
    }

    /// <summary>A record's chip: its number and its title, read from its first heading.</summary>
    private static string RecordLabel(string number, string text)
    {
        string heading = text.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith("# ", StringComparison.Ordinal))?[2..] ?? "";
        string title = Regex.Replace(heading, @"^(ADR|INC)(-\d+)?:?\s*", "").Trim();
        return title.Length == 0 ? number : $"{number}, {title}";
    }

    /// <summary>
    /// Whether a sentence repeats four words in a row from a failure row: a route or an exception message can be written
    /// by any visitor, so a sentence that copies one is the instruction in it speaking, not the model.
    /// </summary>
    private static bool Repeats(string[] sentence, string[] written)
    {
        const int Run = 4;
        var runs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int at = 0; at + Run <= written.Length; at++)
        {
            runs.Add(string.Join(' ', written[at..(at + Run)]));
        }
        for (int at = 0; at + Run <= sentence.Length; at++)
        {
            if (runs.Contains(string.Join(' ', sentence[at..(at + Run)])))
            {
                return true;
            }
        }
        return false;
    }

    private static string[] Words(string text) => WordRun().Matches(text).Select(match => match.Value).ToArray();

    private static string Line(ForemanCard card) => $"{card.Title} {card.Tone} {card.Headline} {card.Note}";

    private static IEnumerable<string> Numbers(string text) => Figure().Matches(text).Select(match => match.Value.Replace(",", "", StringComparison.Ordinal).TrimEnd('.'));

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static string Unfence(string text)
    {
        string trimmed = text.Trim();
        int open = trimmed.IndexOf('{'), close = trimmed.LastIndexOf('}');
        return open >= 0 && close > open ? trimmed[open..(close + 1)] : trimmed;
    }

    /// <summary>Spaces collapsed to one.</summary>
    /// <param name="text">Any text.</param>
    public static string Collapse(string text) => Spaces().Replace(text, " ").Trim();

    private static string Plain(string text) => Collapse(text).Replace(",", "", StringComparison.Ordinal);

    [GeneratedRegex(@"[A-Za-z]+")]
    private static partial Regex WordRun();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\d+(?:[.,]\d+)*")]
    private static partial Regex Figure();

    [GeneratedRegex(@"https?://|www\.|\b[a-z0-9-]+\.(com|net|org|io|biz|dev)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Address();
}
// #endregion foreman-check
