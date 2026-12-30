namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// The 6 AM apply list's order under RULE 76 check 2: fully remote first, then St. Louis-area hybrid at one day or less
/// (or days unknown), then every other US hybrid or onsite role (WorkArrangement), each group in the order its files
/// give (the jobs lane's D10) with the senior third laid over it inside the group (SeniorMix). A role whose arrangement
/// nothing read goes with the third group, never the first. Then the floor: of the morning's room, a set number of places
/// is kept for the third group when it has rows that passed every gate, so a long remote list never takes hybrid and
/// onsite roles to zero (STRATEGY choice 1). The floor moves the third group's first rows up to the room's last
/// places and the rows they pass go right after them, so nothing is dropped; 0 turns it off, and a room of one keeps its
/// one place for the top row.
/// </summary>
public static class ApplyOrder
{
    /// <summary>The group a read arrangement orders in: unknown is the third.</summary>
    /// <param name="arrangement">WorkArrangement's group, or null when nothing read it.</param>
    public static int Group(int? arrangement) => arrangement is WorkArrangement.Remote or WorkArrangement.StLouis ? arrangement.Value : WorkArrangement.Other;

    /// <summary>The list in the apply order.</summary>
    /// <typeparam name="T">The row.</typeparam>
    /// <param name="ranked">The rows in their files' order.</param>
    /// <param name="arrangement">A row's arrangement group, or null.</param>
    /// <param name="senior">True for a Senior role that pays (SeniorMix.Counts).</param>
    /// <param name="room">The morning's room.</param>
    /// <param name="kept">The places kept for the third group; 0 for none.</param>
    public static IReadOnlyList<T> Order<T>(IReadOnlyList<T> ranked, Func<T, int?> arrangement, Func<T, bool> senior, int room, int kept)
    {
        var grouped = new List<(T Row, bool Other)>(ranked.Count);
        foreach (int group in new[] { WorkArrangement.Remote, WorkArrangement.StLouis, WorkArrangement.Other })
        {
            grouped.AddRange(SeniorMix.Order([.. ranked.Where(row => Group(arrangement(row)) == group)], senior).Select(row => (row, group == WorkArrangement.Other)));
        }
        return [.. Floor(grouped, room, kept).Select(pair => pair.Row)];
    }

    private static List<(T Row, bool Other)> Floor<T>(List<(T Row, bool Other)> list, int room, int kept)
    {
        int want = Math.Min(Math.Min(Math.Max(0, kept), Math.Max(0, room - 1)), list.Count(pair => pair.Other));
        int move = want - list.Take(room).Count(pair => pair.Other);
        if (move <= 0)
        {
            return list;
        }
        var moved = list.Select((pair, i) => (pair, i)).Skip(room).Where(item => item.pair.Other).Take(move).Select(item => item.i).ToHashSet();
        var order = list.Where((_, i) => !moved.Contains(i)).ToList();
        order.InsertRange(room - move, moved.Order().Select(i => list[i]));
        return order;
    }
}
