namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87's InMail (answer A3): a paired invite row whose Connect asks for an email address goes as a Premium InMail,
/// its subject the posting's title. It is held to a message's evidence (the thread read back, a screenshot), recorded as
/// INMAIL SENT on channel LinkedIn InMail, counted as a message and an action and never as an invite, and the day's
/// message room shrinks by it (answer A7). Mocks only.
/// </summary>
public sealed class InMailTests
{
    private const string Note = "Kevin,\n\nI saw your Staff Engineering Manager, Security posting and wanted to put a person behind the resume.\n\nBuilt with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=abc123\n\njobs.ashbyhq.com/pomelo-care/29\n\nIs it a bad idea to connect?\n\nSteve";

    private static readonly WorkRow Row = new(1, "Kevin Hobson", "Pomelo Care", WorkAction.Invite, "texts/01.txt", "abc123", "https://www.linkedin.com/in/kh/", "QUEUE-hotmgr-2026-12-03.md:7", Role: "Staff Engineering Manager, Security", Pair: Pairing.PairMark("jobs.ashbyhq.com/pomelo-care/29", 7));

    private static RowResult Sent(string? readBack, string? screenshot, string confirmation = InMail.Mark + " Staff Engineering Manager, Security") =>
        new(1, "sent", null, "Kevin Hobson", "VP Engineering", Row.Url, new RowEvidence(null, null, readBack, confirmation, screenshot));

    [Fact]
    public void An_InMail_is_held_to_a_message_s_evidence_and_needs_no_Pending()
    {
        Assert.True(InMail.Sent(Sent(Note, "shots/row-01.jpg")));
        Assert.Empty(EvidenceCheck.Missing(WorkAction.Invite, Note, Sent(Note, "shots/row-01.jpg")));
        Assert.Contains("no screenshot", EvidenceCheck.Missing(WorkAction.Invite, Note, Sent(Note, null)));
        Assert.Contains("sent bubble differs from the worklist text", EvidenceCheck.Missing(WorkAction.Invite, Note, Sent("Kevin,\n\nHi.", "shots/row-01.jpg")));
        Assert.Contains("button not read as Pending", EvidenceCheck.Missing(WorkAction.Invite, Note, Sent(Note, "shots/row-01.jpg", confirmation: "Counter read 251/300")));
    }

    [Fact]
    public void Its_row_is_an_InMail_message_with_the_paired_marker_never_an_invite()
    {
        var record = new SendRecord(Row, Sent(Note, "shots/row-01.jpg"), Note, [], "claude-sonnet-5-5", "shots/row-01.jpg");
        string[] cells = TrackerKinds.Seven(TrackerCsvText.Parse(TrackerRowFile.Line(record, new DateTimeOffset(2026, 12, 3, 13, 1, 0, TimeSpan.Zero)))[0]);

        Assert.Equal(InMail.Channel, cells[3]);
        Assert.StartsWith("INMAIL SENT by Claude", cells[6], StringComparison.Ordinal);
        Assert.EndsWith(" | PAIRED:jobs.ashbyhq.com/pomelo-care/29 | MATCH:7 T2", cells[6], StringComparison.Ordinal);
        Assert.True(TrackerKinds.IsMessage(cells));
        Assert.False(TrackerKinds.IsInvite(cells));
        var counts = OutreachCounts.From([cells], new DateOnly(2026, 12, 3));
        Assert.Equal((0, 1, 1), (counts.InvitesToday, counts.MessagesToday, counts.ActionsToday));
    }

    [Fact]
    public void The_message_room_shrinks_by_the_InMails_the_invites_lane_sent()
    {
        var ceilings = new Ceilings(14, 26, 40, 98, 90);
        var counts = new OutreachCounts(40, 0, 20, 20);

        Assert.Equal(6, counts.MessageRoom(ceilings, plannedInvites: 10));
        Assert.Equal(4, counts.MessageRoom(ceilings, plannedInvites: 10, inMails: 2));
    }
}
