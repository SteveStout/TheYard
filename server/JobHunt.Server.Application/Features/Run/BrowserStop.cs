namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The stops that are the box's browser and not LinkedIn: the recount that met browser_down, a freeze whose browser
/// probe failed after it, a LinkedIn lane that answered browser_down and named nothing else, and the feed read after an
/// invites run with no result that met browser_down. Each holds the rest of its run as any stop does, but none writes the
/// day's LinkedIn-closed mark, because LinkedIn put nothing on the account: a later run behind a browser that answers
/// does the day's work. A checkpoint, a CAPTCHA, a sign-in, a restriction, the weekly limit, a blocked row and a run with
/// no answer still write it.
/// </summary>
public static class BrowserStop
{
    /// <summary>The recount's stop when the page stopped answering.</summary>
    public const string Recount = "stop condition browser_down on the recount";

    /// <summary>The words of a freeze whose browser probe failed after it.</summary>
    public const string ProbeFailed = "froze and the browser probe after it failed";

    /// <summary>The words of a LinkedIn lane whose own answer was browser_down, with no row blocked and no send off its list.</summary>
    public const string Down = "met browser_down and named nothing else";

    /// <summary>The feed read's answer when the browser was down, at the end of an invites stop.</summary>
    public const string FeedDown = "the feed read met browser_down";

    /// <summary>The stop of a lane that did not finish clean.</summary>
    /// <param name="lane">The lane.</param>
    public static string Unclean(Lane lane) => $"{RunSlot.Word(lane)} lane did not finish clean, read its DONE note";

    /// <summary>
    /// True when the stop is the browser alone, so the day's mark is not written. The line is matched whole, as the code
    /// above writes it: a stop can carry words read off a page after its own, and those words never reopen a day.
    /// </summary>
    /// <param name="stop">The stop line.</param>
    public static bool Is(string? stop) =>
        stop is not null && (stop == Recount || stop == $"{Unclean(Lane.Invites)}; {FeedDown}"
            || RunSlot.Order.Any(lane => stop == $"{RunSlot.Word(lane)} lane {Down}" || stop.StartsWith($"{RunSlot.Word(lane)} lane {ProbeFailed}: ", StringComparison.Ordinal)));
}
