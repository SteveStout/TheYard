// Why a publish would stop now (ADR: LinkedIn posting through the self-serve API), each reason a code with its plain
// sentence. The dry run lists every one; publish refuses with them before anything is sent, and the chat falls back to
// the browser route. The reasons LinkedIn's own answers give (document_refused, post_refused, version_retired) are
// named here too, so every sentence the chats read lives in one place.
namespace TheYard.Domain.Features.Blog;

/// <summary>What the refusal checks read.</summary>
/// <param name="State">The connection's state, LinkedInClock's word.</param>
/// <param name="Parts">The post's LinkedIn parts.</param>
/// <param name="BlogLinkedInUrl">The blog post's LinkedInUrl as kept.</param>
/// <param name="Title">The document title that would go out.</param>
/// <param name="DocumentsAllowed">The connect's carousel check.</param>
public sealed record LinkedInPublishFacts(string State, LinkedInPostParts Parts, string BlogLinkedInUrl, string Title, bool? DocumentsAllowed);

/// <summary>The refusal checks and their sentences.</summary>
public static class LinkedInRefusals
{
    /// <summary>Every reason a publish would stop now, in the order they are checked; empty when it may go.</summary>
    /// <param name="facts">What is read.</param>
    public static IReadOnlyList<string> Of(LinkedInPublishFacts facts)
    {
        var reasons = new List<string>();
        var parts = facts.Parts;
        if (facts.State == LinkedInClock.NotSetUp)
        {
            reasons.Add("not_set_up");
        }
        else if (facts.State == LinkedInClock.NotConnected)
        {
            reasons.Add("not_connected");
        }
        else if (facts.State == LinkedInClock.LapsedState)
        {
            reasons.Add("lapsed");
        }
        if (parts.Status == LinkedInPostParts.Unknown || parts.CommentState == LinkedInPostParts.Unknown)
        {
            reasons.Add("outcome_unknown");
        }
        if (parts.ShareUrn is not null || IsLivePost(facts.BlogLinkedInUrl))
        {
            reasons.Add("already_posted");
        }
        if (parts.TagsPeople)
        {
            reasons.Add("tags_people");
        }
        if (string.IsNullOrWhiteSpace(parts.FeedText))
        {
            reasons.Add("no_text");
        }
        else if (parts.FeedText.Length > LinkedInText.MostFeedText)
        {
            reasons.Add("text_too_long");
        }
        if (parts.CarouselPdf is null)
        {
            reasons.Add("no_carousel");
        }
        if (facts.Title.Length > LinkedInText.MostTitle)
        {
            reasons.Add("title_too_long");
        }
        if ((parts.FirstComment?.Length ?? 0) > LinkedInText.MostComment)
        {
            reasons.Add("comment_too_long");
        }
        if (facts.DocumentsAllowed == false)
        {
            reasons.Add("documents_off");
        }
        return reasons;
    }

    /// <summary>
    /// True when a blog post's LinkedInUrl is a LinkedIn post's address: anything but the "?pending=" placeholder a post
    /// carries before it goes out. A post that went out by the browser is never sent a second time.
    /// </summary>
    /// <param name="url">The blog post's LinkedInUrl.</param>
    public static bool IsLivePost(string url) =>
        !string.IsNullOrWhiteSpace(url) && !url.Contains("?pending=", StringComparison.Ordinal);

    /// <summary>The plain sentence for a reason; an unknown code reads as itself.</summary>
    /// <param name="reason">The code.</param>
    public static string Sentence(string reason) => reason switch
    {
        "not_set_up" => "The LinkedIn app is not set up yet, so this post goes by the browser.",
        "not_connected" => "Nobody is connected yet, so this post goes by the browser.",
        "lapsed" => "The LinkedIn connection has lapsed, so this post goes by the browser until it is renewed.",
        "tags_people" => "Tagging a person needs the browser.",
        "no_carousel" => "No carousel PDF is saved for this post.",
        "no_text" => "No feed text is saved for this post.",
        "text_too_long" => "The feed text is over 3,000 characters, the most LinkedIn's composer takes.",
        "title_too_long" => "The document title is over 58 characters.",
        "comment_too_long" => "The first comment is over 1,250 characters.",
        "changed_since_dry_run" => "The post changed since the dry run, so run the dry run again and show it.",
        "already_posted" => "This post is already on LinkedIn, so it is never sent again.",
        "documents_off" => "LinkedIn refused the carousel upload at connect, so the carousel goes by the browser.",
        "outcome_unknown" => "A call's answer never came back, so read the live post and settle it before anything else is sent.",
        "document_refused" => "LinkedIn would not take the carousel, so the carousel needs the browser.",
        "post_refused" => "LinkedIn refused the post; its answer is in last_error.",
        "version_retired" => "LinkedIn says this API version is retired; the version constant needs a bump.",
        _ => reason,
    };
}
