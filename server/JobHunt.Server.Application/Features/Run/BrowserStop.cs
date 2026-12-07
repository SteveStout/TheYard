namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The stops that are the box's browser and not LinkedIn: the recount that met browser_down, and a freeze whose browser
/// probe failed after it. Each holds the rest of its run as any stop does, but neither writes the day's LinkedIn-closed
/// mark, because LinkedIn put nothing on the account: a later run behind a browser that answers may still do the day's
/// work. A checkpoint, a CAPTCHA, a sign-in, a restriction, the weekly limit, a blocked row and a run with no answer still
/// write it.
/// </summary>
public static class BrowserStop
{
    /// <summary>The recount's stop when the page stopped answering.</summary>
    public const string Recount = "stop condition browser_down on the recount";

    /// <summary>The words of a freeze whose browser probe failed after it.</summary>
    public const string ProbeFailed = "froze and the browser probe after it failed";

    /// <summary>True when the stop is the browser alone, so the day's mark is not written.</summary>
    /// <param name="stop">The stop line.</param>
    public static bool Is(string? stop) =>
        stop is not null && (stop == Recount || stop.Contains(ProbeFailed, StringComparison.Ordinal));
}
