namespace JobHunt.Server.Tests;

/// <summary>
/// An accepted connection the reply lane could only hold as "company unread" is read once on their profile
/// (nightly/accept-employers.tsv, written by the employer read): a person who is not a target is retired for good on the
/// next morning and never carried, and a person at a target company is held with the company read until the reply lane's
/// draft for them arrives, which then goes out as their one message. Made-up people on the Morning's fake share (RULE 79).
/// </summary>
public sealed class EmployerReadsTests
{
    private const string Queue = "nightly/2026-11-03/0400-reply-opus-5-5/linkedin-queue.md";
    private const string Drafts = "nightly/2026-11-03/0400-reply-opus-5-5/drafts";

    private const string Held = """
        <!-- reply-queue: 2 -->

        ## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)
        - **Pete Peer** | - | - | held: company unread; no tracker row names an invite to them; accepted per LinkedIn's 8:18 AM CST 11/2 digest, the headline names no company
        - **Lea Leader** | - | - | held: company unread; no tracker row names an invite to them; accepted per LinkedIn's 8:18 AM CST 11/2 digest, the headline names no company
        - **Una Unread** | - | - | held: company unread; no tracker row names an invite to them; the digest prints no headline
        - **Rae Research** | - | - | held: company unread; no tracker row names an invite to them; the digest prints no headline
        - **Nia None** | - | - | held: company unread; no tracker row names an invite to them; the digest prints no headline
        """;

    private const string Reads = "Person\tProfile\tEmployer\tTitle\tReadDate\tVerdict\tWhy\tPurpose\n"
        + "Pete Peer\thttps://www.linkedin.com/in/pete-peer/\tAcme\tSenior .NET Engineer\t2026-11-02\tclosed\ta peer below Senior Manager (Senior .NET Engineer)\t\n"
        + "Lea Leader\thttps://www.linkedin.com/in/lea-leader/\tContoso\tVP of Engineering\t2026-11-02\ttarget\tVP of Engineering at Contoso; an application in the last 60 days (Count 9100)\tapplied\n"
        + "Rae Research\thttps://www.linkedin.com/in/rae-research/\tAlder Health\tDirector of Engineering\t2026-11-02\ttarget\tDirector of Engineering at Alder Health; on the research list\tresearch\n"
        + "Nia None\thttps://www.linkedin.com/in/nia-none/\tNorthwind\tCTO\t2026-11-02\ttarget\tCTO at Northwind; no application in 60 days (NETWORK ONLY)\tnone\n";

    private static async Task<Worklist> BuildAsync(Morning morning, string queue)
    {
        morning.Share.Files[Queue] = queue;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(new DateOnly(2026, 11, 3), default);
        return await builder.MessagesAsync(reads, 5, false, default);
    }

    [Fact]
    public async Task A_company_unread_person_is_closed_for_good_or_held_with_the_company_read_never_carried_blind()
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        morning.Share.Files[EmployerReads.Path] = Reads;

        Worklist first = await BuildAsync(morning, Held);

        Assert.Equal("retired, settled for good: held by the reply lane: not a target: a peer below Senior Manager (Senior .NET Engineer), read on the profile 2026-11-02; thread closed",
            Assert.Single(first.Dropped, d => d.What == "Pete Peer").Reason);
        Assert.Equal("held by the reply lane: company read on the profile 2026-11-02: VP of Engineering at Contoso; the reply lane drafts the one follow-up on its next run",
            Assert.Single(first.Dropped, d => d.What == "Lea Leader").Reason);
        Assert.StartsWith("held by the reply lane: company unread", Assert.Single(first.Dropped, d => d.What == "Una Unread").Reason, StringComparison.Ordinal);
        Assert.StartsWith("retired, settled for good: held by the reply lane: network only, no purpose: CTO at Northwind", Assert.Single(first.Dropped, d => d.What == "Nia None").Reason, StringComparison.Ordinal);
        Assert.Contains("pete peer\t2026-11-03\tnot a target", morning.Share.Files[WritePolicy.RetiredTable], StringComparison.Ordinal);
        WorkRow row = Assert.Single(first.Rows);
        Assert.Equal(("Rae Research", "Alder Health", WorkAction.Message, "https://www.linkedin.com/in/rae-research/"), (row.Person, row.Company, row.Action, row.Url));
        Assert.Matches(@"^Rae,\n\nThanks for connecting; I appreciate it\.\n\nI build with AI and gate it so quality never slides\. You can check my work in two minutes:\n\nhttps://theyard\.stevenstout\.biz/\?view=review&r=[a-z0-9]{6}\n\nI am a Lead / Staff \.NET Engineer;", first.Texts[row.Row]);

        Worklist next = await BuildAsync(morning, Held);
        Assert.DoesNotContain(next.Dropped, d => d.What is "Pete Peer" or "Nia None");
        Assert.Single(next.Dropped, d => d.What == "2 people");
    }

    [Fact]
    public async Task The_reply_lane_s_draft_for_the_company_read_goes_out_as_the_person_s_one_message()
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"),
            Fixture.Read("tracker.csv") + "9100,Lea Leader,Contoso,LinkedIn,11/2/2026,,\"INVITE ACCEPTED (LinkedIn digest 11/2). NETWORK read: VP of Engineering at Contoso, profile read 11/2.\"\n");
        morning.Share.Files[EmployerReads.Path] = Reads;
        morning.Share.Files[$"{Drafts}/li-followup-contoso.txt"] = "Lea,\n\nThanks for connecting; I appreciate it.\n\nI build with AI and gate it so quality never slides. You can check my work in two minutes:\n\ntheyard.stevenstout.biz/?view=review&r=[code]\n\nWhat is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?\n\nThanks,\nSteve\n";
        string queue = "<!-- reply-queue: 2 -->\n\n## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)\n"
            + $"- **Lea Leader** | Contoso | Count 9100 | draft: {Drafts}/li-followup-contoso.txt\n";

        Worklist list = await BuildAsync(morning, queue);

        WorkRow row = Assert.Single(list.Rows);
        Assert.Equal(("Lea Leader", "Contoso", WorkAction.Message), (row.Person, row.Company, row.Action));
    }

    [Theory]
    [InlineData("company unread; no tracker row names an invite to them", true)]
    [InlineData("no accepted invitee at Homebound", false)]
    public void Only_the_company_unread_hold_takes_a_read(string held, bool unread) => Assert.Equal(unread, EmployerReads.Unread(held));
}
