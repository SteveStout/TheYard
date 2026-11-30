using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Applications;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// An opportunity's key, built by code and never by a model: the company's key and the requisition id when a row names
/// one ("acme|req:6222461004"), else the company's key, the role normalised and the month of first contact
/// ("acme|staff software engineer|2026-09"). A second application to the same company and role within the window joins
/// the opportunity; a later one starts a new one. Two applications to one requisition are two events on one opportunity.
/// </summary>
public static partial class OpportunityKeys
{
    /// <summary>Days after an opportunity's last event within which a second application to the same role joins it.</summary>
    public const int JoinWindowDays = 60;

    /// <summary>The longest key the table holds.</summary>
    public const int MostLength = 300;

    /// <summary>The key of a requisition, or of a role in a month.</summary>
    public static string Key(string companyKey, string? reqId, string role, DateOnly firstContact)
    {
        string key = reqId is { Length: > 0 }
            ? $"{companyKey}|req:{reqId}"
            : $"{companyKey}|{role}|{firstContact.Year:D4}-{firstContact.Month:D2}";
        return key.Length > MostLength ? key[..MostLength] : key;
    }

    /// <summary>
    /// A role normalised for the key: lower case, punctuation to spaces, a leading "remote" dropped, and the company's own
    /// name dropped when the role was written after it.
    /// </summary>
    public static string NormalRole(string? role, string companyKey)
    {
        string normal = ApplicationCap.Normal(role ?? string.Empty);
        if (companyKey.Length > 0 && normal.StartsWith(companyKey + " ", StringComparison.Ordinal))
        {
            normal = normal[(companyKey.Length + 1)..];
        }
        normal = RemoteLead().Replace(normal, string.Empty);
        return normal.Length > 120 ? normal[..120].Trim() : normal.Trim();
    }

    /// <summary>
    /// The first job title the text names: a run of capitalised words that ends in a title noun (Engineer, Developer,
    /// Architect, Manager, Director, Lead and the like) with an optional " - Area" after it; empty when none is found.
    /// </summary>
    public static string RoleIn(string? text) =>
        Title().Match(text ?? string.Empty) is { Success: true } match ? match.Value.Trim().TrimEnd(',', '.', ';', ':') : string.Empty;

    /// <summary>The normalised role an opportunity joins on: the middle of a role key, or the role title's for a requisition key.</summary>
    public static string RoleOf(string key, string? roleTitle, string companyKey)
    {
        string[] parts = key.Split('|');
        return parts.Length == 3 ? parts[1] : NormalRole(OpportunityKeys.RoleIn(roleTitle) is { Length: > 0 } title ? title : roleTitle, companyKey);
    }

    /// <summary>True when an application on <paramref name="day"/> may join an opportunity whose last event fell on <paramref name="lastEvent"/>.</summary>
    public static bool InWindow(DateOnly lastEvent, DateOnly day) => day.DayNumber - lastEvent.DayNumber is >= 0 and <= JoinWindowDays;

    [GeneratedRegex(@"^(?:remote\s+)+")]
    private static partial Regex RemoteLead();

    [GeneratedRegex(@"(?:\b(?:Sr\.|[A-Z][a-z][\w+#/&\-]*|VP|SVP|EVP|AI|ML|QA|UI|UX|\.NET|C#),?\s){0,5}(?:Engineer|Developer|Architect|Manager|Director|Lead|Programmer|Engineering|Development|Head of [A-Z]\w+)\b(?:\s(?:I{1,3}|IV|V))?(?:\s[-:]\s[A-Z][\w.+#/&]*(?:\s[A-Z][\w.+#/&]*){0,3})?")]
    private static partial Regex Title();
}
