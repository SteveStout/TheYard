// The job-hunt share's dial words (ADR: One frame for every resource, the addendum on a dial's own words): the
// transactions dial's one sentence under its ring, which names the listings line that lights it amber, and the hour's
// folder listings both that sentence and the walking row read. Its own file because ShareCard.cs is near the cap.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The share's dial sentence and the hour's listings it quotes.</summary>
public static class ShareDialWords
{
    /// <summary>
    /// The transactions dial's one sentence (ADR-102, the addendum on a dial's own words): the amber is the listings
    /// rule, so the dial says so first; lit, which line lit it; the ring always counts every transaction against the
    /// alert's line.
    /// </summary>
    /// <param name="thisHour">The hour's transactions; null when not read.</param>
    /// <param name="line">The alert's line; null when not read.</param>
    /// <param name="listings">The hour's folder listings; null when not read.</param>
    /// <param name="tone">The dial's tone.</param>
    public static string Transactions(double? thisHour, double? line, double? listings, string tone)
    {
        if (line is not { } l)
        {
            return "Not read: the alert's line is not read.";
        }
        string of = l.ToString("N0", CultureInfo.InvariantCulture), cap = CloudThresholds.ShareWalkingListings.ToString("N0", CultureInfo.InvariantCulture);
        return tone switch
        {
            "alarm" => $"Red: {ResourceView.Number(thisHour)} transactions this hour, at or over the alert's {of}.",
            "warning" => $"Amber: {ResourceView.Number(listings)} folder listings this hour, over the {cap} line; the ring counts every transaction against the alert's {of}.",
            _ => $"Amber also when folder listings pass {cap} an hour; the ring counts every transaction against the alert's {of}.",
        };
    }

    /// <summary>The hour's folder listings: the kept minutes' sum, else the newest kept hour; null when neither is read.</summary>
    public static double? ListingsNow(ResourceCardInputs inputs) =>
        ResourceView.HourSum(inputs, "listings") ?? (Series.Decode(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("listings_hourly")) is { Count: > 0 } kept ? kept[^1].Value : null);
}
