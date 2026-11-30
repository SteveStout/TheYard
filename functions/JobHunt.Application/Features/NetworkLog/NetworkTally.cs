namespace JobHunt.Application.Features.NetworkLog;

/// <summary>The pass's running counts.</summary>
internal sealed class NetworkTally
{
    /// <summary>Rows written or moved.</summary>
    public int Upserted { get; set; }

    /// <summary>Rows stopped or closed.</summary>
    public int Stopped { get; set; }

    /// <summary>Rows made Quiet.</summary>
    public int Quiet { get; set; }

    /// <summary>Strangers on a personal address, left out.</summary>
    public int Personal { get; set; }

    /// <summary>Rows owed a follow-up this Monday.</summary>
    public int Due { get; set; }

    /// <summary>Drafts, or would-drafts, that passed their checks.</summary>
    public int Drafted { get; set; }

    /// <summary>Due rows whose render failed a check.</summary>
    public int RenderFailed { get; set; }

    /// <summary>Drafts, or would-drafts, that name a post.</summary>
    public int Posts { get; set; }

    /// <summary>LinkedIn spool rows read.</summary>
    public int LinkedIn { get; set; }

    /// <summary>Email reconnects sent and read back from Sent.</summary>
    public int Sent { get; set; }

    /// <summary>Email reconnects a guard held.</summary>
    public int Held { get; set; }

    /// <summary>Sent reconnects a delivery failure came back for.</summary>
    public int Bounced { get; set; }

    /// <summary>Threads left unread for want of time.</summary>
    public int Cut { get; set; }
}
