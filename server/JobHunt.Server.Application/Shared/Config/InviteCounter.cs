namespace JobHunt.Server.Application.Shared.Config;

/// <summary>
/// What a live invites run is told about LinkedIn's note counter. The program drops any note at or over
/// <see cref="TextCheck.InviteCap"/> before the worklist is written, so a cap read in the dialog is never a reason to fail a
/// row: an empty box's counter read off a screenshot at scale 0.5 once read 0/300 as 0/200, and the run failed its first
/// row on it and the other nine without opening them. Each row opens its own dialog, the counter that decides is the one
/// read after typing, and a screenshot of the counter is taken at scale 1. Dry runs and the canary keep their own lines.
/// </summary>
public static class InviteCounter
{
    /// <summary>The line appended to a live invites run's prompt.</summary>
    public static string Line { get; } =
        $" Every note on this worklist is under LinkedIn's {TextCheck.InviteCap} characters: the program checked each one before writing the worklist, so a note limit read in the dialog is never a reason to fail a row."
        + " Each row must open its own dialog and type its note; a row fails on its own typed counter, never on what another row's dialog showed."
        + " The counter that decides is the one read after typing, with `find` or `read_page`; when a screenshot has to read it, take it at scale 1, never at scale 0.5, where 300 reads as 200.";
}
