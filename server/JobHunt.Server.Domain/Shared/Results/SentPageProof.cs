namespace JobHunt.Server.Domain.Shared.Results;

/// <summary>
/// Proves a claimed invite on LinkedIn's sent-invitations page. A card there is an invitation still waiting, Pending
/// with a Withdraw button, so the person's name on a card proves the send whatever the Connect button and the note box
/// read back in the run. On 11/29 the invites run met its turns on row 9 and gave no result, so every send it had made
/// stood UNVERIFIED on the evidence check alone and the day's LinkedIn closed behind it. The names are compared as
/// <see cref="PersonGate.Name"/> reads them, less their periods, so "Manoj A." on the worklist is "Manoj A" on a card.
/// A page that was not read changes nothing; a page that was read and does not hold the name adds that to what the send
/// lacks.
/// </summary>
public static class SentPageProof
{
    /// <summary>What a send lacks when the sent page was read and its person is not on it.</summary>
    public const string NotOnPage = "not on the sent page";

    /// <summary>What the send still lacks once the sent page is read: empty when its person is on a card.</summary>
    /// <param name="missing">What the evidence check found missing.</param>
    /// <param name="person">The person the send names.</param>
    /// <param name="cards">The names on the sent page's cards, null when the page was not read.</param>
    public static IReadOnlyList<string> Settle(IReadOnlyList<string> missing, string? person, IReadOnlyCollection<string>? cards)
    {
        if (missing.Count == 0 || cards is null)
        {
            return missing;
        }
        return Holds(person, cards) ? [] : [.. missing, NotOnPage];
    }

    /// <summary>True when the person is on one of the sent page's cards.</summary>
    /// <param name="person">The person the send names.</param>
    /// <param name="cards">The names on the sent page's cards.</param>
    public static bool Holds(string? person, IReadOnlyCollection<string> cards)
    {
        string name = Plain(person ?? string.Empty);
        return name.Length > 0 && cards.Any(card => Plain(card) == name);
    }

    private static string Plain(string name) => PersonGate.Name(name).Replace(".", string.Empty, StringComparison.Ordinal).Trim();
}
