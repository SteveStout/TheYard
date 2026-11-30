namespace JobHunt.Application.Features.NetworkLog;

/// <summary>
/// The shadow's reconnect drafts that Steve neither sent nor touched in seven days, retired once sending is on: with
/// the switch on, QuietRule leaves a row Drafted for as long as its draft exists, so an untouched one would sit for
/// ever. Seven days unsent is his answer, so the draft is deleted and the row closed, never sent. A draft whose HTML
/// is no longer what the shadow wrote was edited by him, and it and its row are left alone.
/// </summary>
/// <param name="rows">The conversation rows.</param>
/// <param name="drafts">The draft port.</param>
/// <param name="share">The share, where the would-send HTML of each draft is kept.</param>
public sealed class ShadowDrafts(IConversationStore rows, IDraftWriter drafts, IMergeStore share)
{
    /// <summary>The days a shadow draft may sit unsent before it is retired.</summary>
    public const int Days = 7;

    /// <summary>The reason a retired row closes with.</summary>
    public const string Reason = "not sent in 7 days";

    /// <summary>Retires each untouched shadow draft seven days old or more; answers how many rows closed.</summary>
    /// <param name="open">The open and drafted rows.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The cancellation.</param>
    public async Task<int> RetireAsync(IReadOnlyList<Conversation> open, DateTimeOffset now, CancellationToken ct)
    {
        var files = new ReconnectFiles(share);
        int closed = 0;
        foreach (var row in open.Where(r => r.State == ConversationState.Drafted && r.DraftChannel == Channel.Email && r.ThreadIds.Count > 0
            && r.DraftId is { Length: > 0 } id && !id.StartsWith(Reconnects.SentPrefix, StringComparison.Ordinal) && !id.StartsWith("retry:", StringComparison.Ordinal)
            && r.DraftedAt is { } at && now - at >= TimeSpan.FromDays(Days)))
        {
            if (await drafts.ReadHtmlAsync(row.DraftId!, ct) is not { } html
                || await files.WouldSendHtmlAsync(DateOnly.FromDateTime(CentralClock.Local(row.DraftedAt!.Value)), row.ThreadIds[0], ct) is not { } written
                || Normal(html) != Normal(written))
            {
                continue;
            }
            await drafts.DeleteDraftAsync(row.DraftId!, ct);
            await rows.SetStateAsync(row.Id, ConversationState.Closed, Reason, ct);
            closed++;
        }
        return closed;
    }

    private static string Normal(string html) => html.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
}
