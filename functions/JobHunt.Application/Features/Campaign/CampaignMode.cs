namespace JobHunt.Application.Features.Campaign;

/// <summary>The campaign's switch, EMAIL_CAMPAIGN: absent or anything but these two is off.</summary>
public enum CampaignMode
{
    /// <summary>Nothing runs.</summary>
    Off,

    /// <summary>Every rule runs and the would-sends are written with Shadow = 1; Gmail is never called.</summary>
    Shadow,

    /// <summary>The emails go out from Steve's Gmail, the cap and the ramp holding the count.</summary>
    On,
}

/// <summary>A pass's outcome: what it came to, its counts and its line for campaign/pass.log.</summary>
public sealed record CampaignPassResult(string Came, int Open, int Eligible, int Written, IReadOnlyDictionary<string, int> Held, string Line)
{
    /// <summary>The emails this pass wrote or sent, each with its lead, for the shadow week's daily report.</summary>
    public IReadOnlyList<(LeadRecord Lead, RenderedEmail Email)> Emails { get; init; } = [];

    /// <summary>The open leads with an address, counted by the kind of public page it came from (CampaignReport.SourceKind).</summary>
    public IReadOnlyDictionary<string, int> AddressesBySource { get; init; } = new Dictionary<string, int>();

    /// <summary>The Gmail thread of each real send, by lead id, for the send-time link-token row (the review, F17).</summary>
    public IReadOnlyDictionary<long, string> Threads { get; init; } = new Dictionary<long, string>();

    /// <summary>The room left under the day's cap after this pass: what the domain search fills (LeaderSearch).</summary>
    public int Room { get; init; }
}
