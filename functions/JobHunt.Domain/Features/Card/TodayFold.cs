namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The card's fold ladder (TodayCard.Render): what it gives up to stay inside the 15-minute cap, a rung at a time and
/// least value first, stopping at the first rung that fits. The 12/10 card ran 22 minutes after its one fold; these
/// rungs, with the stale Left for you items closed, bring that card's shape under the cap with nothing he acts on gone.
/// </summary>
public static class TodayFold
{
    /// <summary>
    /// The rungs, least value first, each rung kept with every rung before it: the sources atop a printed draft
    /// (its OBJECTIVE, FILES READ, THREAD-STATE, NO-RESUME and Channel lines, kept in full in its .gate.md), a reply whose
    /// text is a CRITICAL send above, a lane note that asks nothing, the handled reply's names, the held replies, and
    /// the reply drafts past the newest five. The CRITICAL sends, the unblock rows and the NOT WORKING lines are on no rung.
    /// </summary>
    public static readonly IReadOnlyList<string> Rungs =
        ["the drafts' sources", "the replies repeated from a CRITICAL send", "the lane notes that ask nothing", "the handled names", "the held replies", "the reply drafts"];

    /// <summary>The rung that folds a draft's sources.</summary>
    public const int Sources = 1;

    /// <summary>The rung that folds a reply to its pointer at the CRITICAL send that carries it.</summary>
    public const int Repeats = 2;

    /// <summary>The rung that leaves out a lane's section whose every block asks nothing.</summary>
    public const int Quiet = 3;

    /// <summary>The rung that folds the handled line's names to a pointer at the queue.</summary>
    public const int Names = 4;

    /// <summary>The rung that folds the held replies to one line.</summary>
    public const int Held = 5;

    /// <summary>The rung that folds the reply drafts to the newest five.</summary>
    public const int Drafts = 6;
}
