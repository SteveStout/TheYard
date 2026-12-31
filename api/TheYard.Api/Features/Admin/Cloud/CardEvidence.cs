// The evidence line on every part that reads amber or red (ADR: One frame for every resource, the addendum "a red is
// earned", on the evidence lines): the action and where its line comes from, read from CardRules, in the slot the part
// already has, after a dial's own sentence when it has one. Words only; a part whose card wrote its own "Needs ..." line keeps it.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>Adds each warning or alarm part's action and line, from the rules table, to the words it already carries.</summary>
public static class CardEvidence
{
    private const string Needs = "Needs ";
    private static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById(NightlySlots.ZoneId);

    /// <summary>The card's report with every warning or alarm row, dial and readout line carrying its evidence; a part with no rule is left as it was.</summary>
    /// <param name="view">The completed report.</param>
    /// <param name="key">The card's key on the rail.</param>
    public static CloudReport Attach(CloudReport view, string key)
    {
        string read = ReadAt(DateTimeOffset.FromUnixTimeMilliseconds(view.AsOfMs));
        return view with
        {
            // A dial's evidence goes in its own field, drawn under the ring where it wraps: the absolute is one line inside the
            // ring, and folded into it the words ran past the ring and across the card beside it.
            // A dial that says its own sentence keeps it in front, and the rule's words follow it.
            Dials = [.. view.Dials.Select(dial => Lit(dial.Tone) && !dial.Absolute.Contains(Needs, StringComparison.Ordinal) && !(dial.Evidence?.Contains(Needs, StringComparison.Ordinal) ?? false) && Rule(key, dial.Name) is { } rule
                ? dial with { Evidence = dial.Evidence is { Length: > 0 } own ? $"{own} {Words(rule, read)}" : Words(rule, read) } : dial)],
            // A temperature dial (the box's) the same way: its own sentence while it is fine, its action and line when lit.
            TempDials = [.. view.TempDials.Select(dial => Lit(dial.Tone) && Rule(key, dial.Name) is { } rule ? dial with { Evidence = Words(rule, read) } : dial)],
            // A lead dial (the box's disks) carries its evidence at every tone, green included: its own words, then its line.
            LeadDials = [.. view.LeadDials.Select(dial => Rule(key, LeadPart(dial.Name)) is { } rule
                ? dial with { Evidence = $"{(dial.Evidence is { Length: > 0 } words && (!Lit(dial.Tone) || words.StartsWith(Needs, StringComparison.Ordinal)) ? words : rule.Action)} (the line: {rule.LimitFrom}; read {read} Central)" } : dial)],
            Rows = [.. view.Rows.Select(row => Lit(row.Tone) && !row.Detail.Any(line => line.Text.StartsWith(Needs, StringComparison.Ordinal)) && Rule(key, row.Key) is { } rule
                ? row with { Detail = [.. row.Detail, new CloudLink(Words(rule, read), null)] } : row)],
            Readout = view.Readout with
            {
                Lines = [.. view.Readout.Lines.Select(line => Lit(line.Tone) && !line.Value.Contains(Needs, StringComparison.Ordinal) && Rule(key, line.Label) is { } rule
                    ? line with { Value = $"{line.Value} · {Words(rule, read)}" } : line)],
            },
        };
    }

    /// <summary>The first rule on the card that names the part among its parts, or null.</summary>
    /// <param name="key">The card's key.</param>
    /// <param name="part">The dial's name, the row's key or the readout line's label.</param>
    public static CardRule? Rule(string key, string part) =>
        CardRules.All.FirstOrDefault(rule => rule.Card == key && rule.Level is not ("limit" or CardRules.NoLine) && rule.Part.Split(" | ").Contains(part, StringComparer.Ordinal));

    /// <summary>A lead dial's part in the rules table: its name before the comma, so "Media drive, 20 TB" is "Media drive" whatever size it reads.</summary>
    /// <param name="name">The dial's name.</param>
    public static string LeadPart(string name) => name.Split(',')[0].Trim();

    /// <summary>When a card was read, as its evidence says it: "HH:mm", Central time.</summary>
    /// <param name="at">The card's reading.</param>
    public static string ReadAt(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Central).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The evidence: the action, where the line comes from and when the card was read, Central time.</summary>
    /// <param name="rule">The part's rule.</param>
    /// <param name="read">The read's time, "HH:mm".</param>
    public static string Words(CardRule rule, string read) => $"{rule.Action} (the line: {rule.LimitFrom}; read {read} Central)";

    private static bool Lit(string tone) => tone is "warning" or "alarm";
}
