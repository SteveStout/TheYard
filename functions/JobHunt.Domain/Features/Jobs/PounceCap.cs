using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// How many roles the pounce may hand to the box in one Central day, and what becomes of the rest. Each hand-off starts
/// three runs on the box (the program, its 90-day page and its follow-ups), so a busy day of postings spent most of the
/// day's model budget on the pounce alone. The cap is dispatch/policy.json's <see cref="Key"/>, a whole number, and
/// <see cref="Default"/> when the key is absent, not a number, negative or the file does not read. The day's count is the
/// hand-off files already under nightly/pounce/ whose stamp falls in that Central day, so a restart of the Function never
/// resets it. A role past the cap is not handed off: it is one line of <see cref="RolledPath"/>, and the night's picker,
/// which judges every posting the scan saw open in its last 30 hours with the same JobsGates, puts it on the candidates
/// file the 06:00 apply reads.
/// </summary>
public static partial class PounceCap
{
    /// <summary>The dispatcher's knobs on the share.</summary>
    public const string PolicyPath = "dispatch/policy.json";

    /// <summary>The knob's key in policy.json.</summary>
    public const string Key = "pounce_roles_a_day";

    /// <summary>The cap when the knob is absent or unreadable.</summary>
    public const int Default = 8;

    /// <summary>The rolled file's header line.</summary>
    public const string Header = "at\tkey\tcompany\ttitle";

    /// <summary>The cap policy.json gives, or <see cref="Default"/>.</summary>
    /// <param name="policy">policy.json's text, or null when it is not on the share.</param>
    public static int Read(string? policy)
    {
        if (string.IsNullOrWhiteSpace(policy))
        {
            return Default;
        }
        try
        {
            using var json = JsonDocument.Parse(policy);
            return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty(Key, out var value)
                && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int cap) && cap >= 0 ? cap : Default;
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    /// <summary>How many hand-off files (PounceHandoff.Path's "&lt;yyyyMMdd-HHmmss&gt;Z-&lt;key&gt;.json") were stamped in a Central day.</summary>
    /// <param name="names">The file names in nightly/pounce/.</param>
    /// <param name="day">The Central day.</param>
    public static int HandedOn(IEnumerable<string> names, DateOnly day) =>
        names.Select(n => Handoff().Match(n)).Where(m => m.Success)
            .Count(m => DateOnly.FromDateTime(CentralClock.Local(new DateTimeOffset(DateTime.ParseExact(m.Groups[1].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), TimeSpan.Zero))) == day);

    /// <summary>The Central day's rolled roles, under the hand-offs' folder.</summary>
    /// <param name="day">The Central day.</param>
    public static string RolledPath(DateOnly day) => $"{PounceHandoff.Folder}/rolled-{day:yyyy-MM-dd}.tsv";

    /// <summary>One rolled role's line: when it passed (UTC), its posting key, company and title, tab separated.</summary>
    /// <param name="role">The role.</param>
    public static string Line(CaughtRole role) =>
        string.Join('\t', role.PassedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), role.Key.ToString(CultureInfo.InvariantCulture), Flat(role.Company), Flat(role.Title));

    private static string Flat(string text) => text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    [GeneratedRegex(@"^(\d{8}-\d{6})Z-\d+\.json$")]
    private static partial Regex Handoff();
}
