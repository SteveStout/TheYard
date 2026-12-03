using System.Text.Json;
using System.Text.Json.Serialization;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One person the feed lane found, as the model writes it to candidates.json.</summary>
/// <param name="Person">The leader's name, empty when the invites lane is to find it at send.</param>
/// <param name="Company">The company.</param>
/// <param name="Seat">The seat as read live on the profile this run.</param>
/// <param name="ProfileUrl">The profile's address.</param>
/// <param name="Hot">The bucket, A to E.</param>
/// <param name="Why">Why the company is hot, one line.</param>
/// <param name="CommonPoint">The one thing in common, or "none found".</param>
/// <param name="CommonSource">Where the common point was read.</param>
/// <param name="Band">The RULE 72 pay read: the number, its source and date.</param>
/// <param name="Text">The note or message, with theyard.stevenstout.biz/?r=[code].</param>
/// <param name="Action">invite or message.</param>
/// <param name="Slot">RULE 87: "poster" for the first person found on an apply-list role, "leader" for a Tier 1 row's second; empty otherwise.</param>
/// <param name="Posting">RULE 87: the READY row's link the person pairs with; empty otherwise.</param>
/// <param name="Match">A pounce role's MATCH score, 1 to 10, as the feed scored it; null otherwise.</param>
/// <param name="MatchWhy">Why that score, 20 words or fewer.</param>
/// <param name="CompanyKey">The company's registrable domain read off its own site or LinkedIn company page, for the email leg.</param>
/// <param name="FoundBy">RULE 87 item 1's rung that found a poster: "a" Meet the hiring team, "b" a hiring manager named on a public page, "c" RULE 73's leader one level above the seat; empty otherwise.</param>
public sealed record FeedCandidate(
    [property: JsonPropertyName("person")] string? Person,
    [property: JsonPropertyName("company")] string? Company,
    [property: JsonPropertyName("seat")] string? Seat,
    [property: JsonPropertyName("profile_url")] string? ProfileUrl,
    [property: JsonPropertyName("hot")] string? Hot,
    [property: JsonPropertyName("why")] string? Why,
    [property: JsonPropertyName("common_point")] string? CommonPoint,
    [property: JsonPropertyName("common_source")] string? CommonSource,
    [property: JsonPropertyName("band")] string? Band,
    [property: JsonPropertyName("text")] string? Text,
    [property: JsonPropertyName("action")] string? Action,
    [property: JsonPropertyName("slot")] string? Slot = null,
    [property: JsonPropertyName("posting")] string? Posting = null,
    [property: JsonPropertyName("match")] JsonElement? Match = null,
    [property: JsonPropertyName("match_why")] string? MatchWhy = null,
    [property: JsonPropertyName("company_key")] string? CompanyKey = null,
    [property: JsonPropertyName("found_by")] string? FoundBy = null)
{
    /// <summary>The match as a score, 1 to 10, from a number or a numeric string, or null; a bad value never stops the file reading.</summary>
    [JsonIgnore]
    public int? Score => Match is { } value && (value.ValueKind == JsonValueKind.Number ? value.TryGetInt32(out int number) ? number : 0 : value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out int text) ? text : 0) is int score and >= 1 and <= 10 ? score : null;
}
