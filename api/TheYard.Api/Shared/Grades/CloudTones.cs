// The words and tones every card under Cloud infrastructure shares, so seven cards say "fine" and
// draw green for the same reasons (ADR: The App Service plan, read every minute).

using System.Globalization;

namespace TheYard.Api.Shared.Grades;

/// <summary>Tones as the wire writes them, and the small rules every card's dial and rows share.</summary>
public static class CloudTones
{
    /// <summary>A tone as the wire writes it.</summary>
    public static string Of(PlanTone tone) => tone switch
    {
        PlanTone.Good => "good",
        PlanTone.Warning => "warning",
        PlanTone.Alarm => "alarm",
        _ => "info",
    };

    /// <summary>
    /// A dial's arc: the sustained tone when it is a warning or worse; otherwise green under the
    /// amber mark less five, and black in the last five points before it, a reading worth watching
    /// but not yet a warning.
    /// </summary>
    public static string Dial(double? now, (double Amber, double Red) levels, PlanTone sustained)
    {
        if (sustained is PlanTone.Warning or PlanTone.Alarm)
        {
            return Of(sustained);
        }
        return now is not { } value ? "info"
            : value >= levels.Amber - 5 ? "info"
            : "good";
    }

    /// <summary>
    /// Why a dial's arc is dark, in one sentence under its ring (ADR-102, the addendum on a dial's own words): within five
    /// points of its amber line, or past it and not held fifteen minutes yet. Null on a dial that is not dark, on one read
    /// against no line, and on one whose low side is the bad one (its amber sits above its red).
    /// </summary>
    /// <param name="now">The newest reading, in percent.</param>
    /// <param name="levels">The dial's amber and red lines.</param>
    /// <param name="tone">The dial's tone, as <see cref="Dial"/> gave it.</param>
    public static string? DarkWords(double? now, (double Amber, double Red) levels, string tone)
    {
        if (tone != "info" || now is not { } value || !(levels.Amber < levels.Red) || value < levels.Amber - 5)
        {
            return null;
        }
        string reading = value.ToString("0", CultureInfo.InvariantCulture), line = levels.Amber.ToString("0.#", CultureInfo.InvariantCulture);
        return value >= levels.Amber
            ? $"Dark: {reading} % is past the {line} % amber line, but not for 15 min yet."
            : $"Dark: {reading} % is within 5 points of the {line} % amber line.";
    }

    /// <summary>The window in words, for the chart's title.</summary>
    public static string WindowWords(string window) => window switch
    {
        "7d" => "7 days",
        "30d" => "30 days",
        _ => "24 hours",
    };

    /// <summary>The worse of two tones.</summary>
    public static PlanTone Worse(PlanTone a, PlanTone b) => (PlanTone)Math.Max((int)a, (int)b);
}
