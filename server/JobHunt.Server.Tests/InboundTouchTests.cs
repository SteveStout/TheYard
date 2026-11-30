namespace JobHunt.Server.Tests;

/// <summary>
/// A recruiter's first touch that names a posting is not an application to it. Tracker Count 3930 is an INBOUND email
/// of 11/27, left in Spam with a red flag, that quotes SpaceX's Lead Software Engineer (Full Stack) - Build Reliability
/// and both its Greenhouse ids; on 11/30 the apply lane dropped that posting (JOBS-2026-11-30.md row 3) before the gates
/// as "the tracker shows them submitted", though no application to SpaceX was ever made. A row that records the
/// application, or its rejection or receipt, still holds the posting.
/// </summary>
public sealed class InboundTouchTests
{
    private const string Link = "https://boards.greenhouse.io/spacex/jobs/8955900002";
    private const string Role = "Lead Software Engineer (Full Stack) - Build Reliability";

    /// <summary>Count 3930 as the tracker holds it, its Notes cut at the part the gate reads.</summary>
    private static readonly string[] Inbound =
    [
        "3930", "Timothy A", "SpaceX (via a gmail.com recruiter, firm not named)", "Email", "11/27/2026", "x@example.com",
        "INBOUND 3:04 PM CST 11/27 (Gmail msg 1a21ed3475339fa7, filed in Spam, left there), 'SpaceX Lead Software Engineer (Full Stack) - Build Reliability | Steven Stout': a first touch quoting his Storee Construction and TheYard profile lines and offering to share more about the role. SpaceX's own Greenhouse board lists two postings of the title, 8555708002 ($160,000 to $225,000) and 8955900002 ($185,000 to $265,000), both Hawthorne CA onsite (read 04:05 CST 11/28). RED FLAG RED, 3 flags.",
    ];

    private static PersonGate Gate(params string[][] rows) =>
        new(new GateSources(rows, Fixture.Read("limits.md"), Fixture.Read("rules.md"), Fixture.Read("responders.md"), []), new DateOnly(2026, 11, 30));

    [Fact]
    public void A_recruiter_s_first_touch_naming_the_posting_is_not_an_application()
    {
        Assert.False(Gate(Inbound).Applied("SpaceX", Link, Role));
    }

    [Fact]
    public void The_application_row_still_holds_the_posting()
    {
        string[] applied = ["4001", "", "SpaceX", "Greenhouse", "11/30/2026", "", $"APPLICATION SUBMITTED by Claude. {Role}. Page {Link}."];
        Assert.True(Gate(Inbound, applied).Applied("SpaceX", Link, Role));
    }

    [Fact]
    public void A_rejection_naming_the_posting_still_holds_it()
    {
        string[] rejected = ["4002", "", "SpaceX", "Email", "12/5/2026", "", $"REJECTION for {Role} (8955900002)."];
        Assert.True(Gate(rejected).Applied("SpaceX", Link, Role));
    }
}
