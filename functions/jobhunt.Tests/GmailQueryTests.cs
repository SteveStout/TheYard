using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Every search the Function sends, held character for character to the string it sent at 1.0.4.66, when the
/// use cases still wrote Gmail's syntax themselves. The search is data now (MailSearch) and only the Gmail
/// adapter writes the syntax (GmailQuery); this is the proof that moving it changed nothing Gmail sees. The leads
/// harvest's searches changed on purpose: one sender each, the last week, wherever Gmail filed it.
/// </summary>
public sealed class GmailQueryTests
{
    [Fact]
    public void Every_search_the_Function_sends_is_the_string_it_sent_before()
    {
        var sent = new Dictionary<string, MailSearch>(StringComparer.Ordinal)
        {
            ["in:inbox from:(greenhouse.io OR greenhouse-mail.io OR lever.co OR ashbyhq.com OR myworkday.com OR workday.com OR icims.com OR jobvite.com OR smartrecruiters.com OR taleo.net OR successfactors.com OR bamboohr.com OR workable.com OR workablemail.com)"] = AtsSweep.Search,
            ["from:jobalerts-noreply@linkedin.com newer_than:7d -from:me"] = LeadsHarvest.SearchFor(new LinkedInDigest(), LinkedInAlert.Sender),
            ["from:jobs-noreply@linkedin.com (subject:\"is hiring for\" OR subject:\"apply now to\") newer_than:7d -from:me"] = LeadsHarvest.SearchFor(new LinkedInNudge(), LinkedInNudge.Sender),
            ["from:jobs@my.theladders.com newer_than:7d -from:me"] = LeadsHarvest.SearchFor(new LaddersAlert(), LaddersAlert.Sender),
            ["from:jobs@inform.theladders.com newer_than:7d -from:me"] = LeadsHarvest.SearchFor(new LaddersAlert(), LaddersAlert.InformSender),
            ["from:noreply.jobs2web.com newer_than:7d -from:me"] = LeadsHarvest.SearchFor(new Jobs2WebAlert(), Jobs2WebAlert.Domain),
            ["from:mailer-daemon@googlemail.com subject:\"Delivery Status Notification\" newer_than:2d"] = CampaignInbox.Bounces,
            ["from:pat@acme.com newer_than:15d"] = CampaignInbox.RepliesFrom("pat@acme.com"),
            ["in:inbox"] = InboxTriage.Search,
            ["in:inbox newer_than:2d -from:me"] = HumanMail.Search,
        };
        foreach (var (before, search) in sent)
        {
            Assert.Equal(before, GmailQuery.Compose(search));
        }
        // One search a board's sender, and none of them names the inbox (an alert out of the inbox is still read).
        Assert.Equal(BoardAlerts.All.Sum(board => board.Senders.Count), sent.Keys.Count(key => key.EndsWith(" newer_than:7d -from:me", StringComparison.Ordinal) && !key.StartsWith("in:inbox", StringComparison.Ordinal)));
    }

    [Fact]
    public void After_is_written_in_Unix_seconds_and_the_senders_left_out_come_last()
    {
        var at = new DateTimeOffset(2026, 11, 11, 14, 0, 0, TimeSpan.Zero);
        Assert.Equal("after:1794405600", GmailQuery.Compose(new MailSearch([], [], After: at)));
        Assert.Equal("in:inbox -from:github.com", GmailQuery.Compose(new MailSearch([], [], InboxOnly: true, NotFrom: ["github.com"])));
        Assert.Equal("in:inbox newer_than:1d after:1794405600 -from:me -from:(a.com OR b.com)", GmailQuery.Compose(new MailSearch([], [], true, 1, true, at, ["a.com", "b.com"])));
        Assert.Equal("in:inbox after:1794405600 -from:me -from:(notifications@github.com OR github.com)", GmailQuery.Compose(ReplyDrafts.SearchAt(at.AddHours(2))));
    }
}
