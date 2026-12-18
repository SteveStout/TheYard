// The NOT WORKING lines sorted for the card: a line whose "Needs you:" is anything but "nothing" leads the card with
// what he must do; a line that needs nothing is information, and the media ones among those fold to one count.
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>The NOT WORKING lines split by whether they need him, with the media lines that need nothing folded to one line.</summary>
public static partial class TodayMedia
{
    /// <summary>Whether a line needs him: its "Needs you:" names something other than "nothing", or it has no "Needs you:" at all.</summary>
    /// <param name="line">One NOT WORKING line.</param>
    public static bool NeedsYou(string line)
    {
        int at = line.LastIndexOf("Needs you:", StringComparison.Ordinal);
        return at < 0 || !line[(at + 10)..].TrimStart().StartsWith("nothing", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether a line is about media: its subject (between "NOT WORKING: " and " since ") names the media work, a "media:"
    /// line, a graphics card, a lane whose name or description names a rip, an upscale, a disc, Jellyfin, the seek
    /// thumbnails, an encode or the TV test, or the Jellyfin backup.
    /// </summary>
    /// <param name="line">One NOT WORKING line.</param>
    public static bool IsMedia(string line)
    {
        string subject = line.StartsWith("NOT WORKING: ", StringComparison.Ordinal) ? line[13..] : line;
        int since = subject.IndexOf(" since ", StringComparison.Ordinal);
        return Media().IsMatch(since < 0 ? subject : subject[..since]);
    }

    /// <summary>The lines that need him, in order; then the information lines, the media ones folded to one "Media: n open" line first.</summary>
    /// <param name="lines">The open NOT WORKING lines.</param>
    public static (IReadOnlyList<string> NeedsYou, IReadOnlyList<string> Nothing) Split(IReadOnlyList<string> lines)
    {
        var needs = lines.Where(NeedsYou).ToList();
        var media = lines.Where(l => !NeedsYou(l) && IsMedia(l)).ToList();
        var rest = lines.Where(l => !NeedsYou(l) && !IsMedia(l));
        return (needs, media.Count == 0 ? [.. rest] : [Line(media.Count), .. rest]);
    }

    /// <summary>The one line the media lines that need nothing fold to.</summary>
    /// <param name="open">How many.</param>
    public static string Line(int open) => $"Media: {open} open, none need you (J:\\dispatch\\NOT-WORKING.md)";

    [GeneratedRegex(@"\b(media|gpu\w*|graphics|trickplay\w*|jellyfin|jf-backup|rips?|ripping|upscal\w*|discs?|blu-?ray|encod\w*|remux\w*|tv-autotest|roku)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Media();
}
