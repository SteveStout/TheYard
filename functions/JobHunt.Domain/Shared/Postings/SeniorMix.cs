using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Pay;

namespace JobHunt.Domain.Shared.Postings;

/// <summary>
/// The senior third (about a third of each day's applications go to Senior roles that pay; ADR-125, its addendum):
/// after a list's own rank, a Senior-titled role whose band tops at <see cref="PayFloor.Pass"/> or more takes about one
/// place in three while any are left, and every other role keeps the rest in its own order. It only orders: no role is
/// dropped, a list with no such role keeps its order, and when one kind runs out the other fills every place left.
/// Senior is the title's level as <see cref="PostingLevel"/> reads it, so "Senior Manager" (a manager title) and
/// "Senior Staff" (Staff) are not Senior. The night's picker and the 6 AM apply list both read it.
/// </summary>
public static partial class SeniorMix
{
    /// <summary>One place in this many goes to a Senior role that pays.</summary>
    public const int Every = 3;

    /// <summary>True for a Senior-titled role whose band tops at <see cref="PayFloor.Pass"/> or more; a role with no band never counts.</summary>
    /// <param name="title">The posting's title.</param>
    /// <param name="bandTop">The band's top a year, or null.</param>
    public static bool Counts(string? title, int? bandTop) =>
        PostingLevel.Of(title) == PostingLevel.Senior && bandTop >= PayFloor.Pass;

    /// <summary>
    /// The list in the senior third's order. Each place takes the next role in the list's own rank, unless that would
    /// put the Senior roles that pay above a third of the places so far rounded up (the next other role goes there
    /// instead), or leave them under a third rounded down (the next Senior role that pays goes there instead). So the
    /// first such role sits in places 1 to 3, and each kind keeps its own order.
    /// </summary>
    /// <typeparam name="T">The row.</typeparam>
    /// <param name="ranked">The list in its own rank.</param>
    /// <param name="senior">True for a Senior role that pays (<see cref="Counts"/>).</param>
    public static IReadOnlyList<T> Order<T>(IReadOnlyList<T> ranked, Func<T, bool> senior)
    {
        var seniors = new Queue<int>();
        var others = new Queue<int>();
        for (int i = 0; i < ranked.Count; i++)
        {
            (senior(ranked[i]) ? seniors : others).Enqueue(i);
        }
        var order = new List<T>(ranked.Count);
        int placed = 0;
        for (int place = 1; place <= ranked.Count; place++)
        {
            bool nextIsSenior = seniors.Count > 0 && (others.Count == 0 || seniors.Peek() < others.Peek());
            bool over = placed + 1 > (place + Every - 1) / Every;
            bool under = placed < place / Every;
            bool takeSenior = seniors.Count > 0 && (others.Count == 0 || (nextIsSenior ? !over : under));
            order.Add(ranked[takeSenior ? seniors.Dequeue() : others.Dequeue()]);
            placed += takeSenior ? 1 : 0;
        }
        return order;
    }

    /// <summary>
    /// The band's top a year as a row's band cell writes it ("$190,000-$230,000", "$185K - $240K", "LCA 2026, $193,400"):
    /// the highest dollar figure from $50,000 to $999,999 in the cell, or null when it names none.
    /// </summary>
    /// <param name="cell">The band cell as written.</param>
    public static int? BandTop(string? cell)
    {
        int? top = null;
        foreach (Match m in Dollars().Matches(cell ?? string.Empty))
        {
            decimal value = decimal.Parse(m.Groups["n"].Value.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            int dollars = (int)(m.Groups["k"].Success ? value * 1000 : value);
            if (dollars is >= 50_000 and < 1_000_000 && (top is null || dollars > top))
            {
                top = dollars;
            }
        }
        return top;
    }

    [GeneratedRegex(@"\$\s?(?<n>\d{2,3}(?:,\d{3})+|\d{5,6}|\d{2,3}(?:\.\d+)?)(?:\s?(?<k>[kK])\b)?")]
    private static partial Regex Dollars();
}
