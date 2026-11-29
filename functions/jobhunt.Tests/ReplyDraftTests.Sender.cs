using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Mail from a job board, an ATS or a system on a domain the tracker holds gets no reply draft (ReplySender): the drafts
/// the 11/29 card listed to phil@ziprecruiter.com and systemmessage@paycomonline.com ("Password Reset Request"). The
/// subjects are copied as they came; the rows are trimmed made-up copies.
/// </summary>
public sealed partial class ReplyDraftTests
{
    [Fact]
    public async Task The_pass_queues_no_item_for_a_job_board_an_ATS_or_a_system_sender_and_says_why_once()
    {
        using var scratch = new Scratch();
        scratch.Master("3500,Phil,ZipRecruiter,Email,11/18/2026,phil@ziprecruiter.com,JOB ALERT\r\n"
            + "3501,Paycom,Paycom,Application,11/19/2026,careers@paycomonline.com,APPLICATION SUBMITTED\r\n" + Tracker);
        var inbox = new Inbox([
            new Mail1("n3", "u3", "Phil @ ZipRecruiter <phil@ziprecruiter.com>", "STEVEN, I think this job might be right for you!", Now.AddMinutes(-5), "A new job near you"),
            new Mail1("n4", "u4", "systemmessage@paycomonline.com", "Password Reset Request", Now.AddMinutes(-4), "Reset your password"),
            .. Mails(),
        ]);

        await new ReplyDrafts(scratch.Store, inbox, null, new Fixed(Now)).RunAsync(CancellationToken.None);

        Assert.False(scratch.Has("dispatch/ready/12-replydraft-n3.md"));
        Assert.False(scratch.Has("dispatch/ready/12-replydraft-n4.md"));
        Assert.True(scratch.Has("dispatch/ready/12-replydraft-m1.md"));
        string log = scratch.Text(ReplyDraft.Log);
        Assert.Contains("skipped n3: a job board's or an ATS's mail, no reply is drafted", log, StringComparison.Ordinal);
        Assert.Contains("skipped n4: a system message, no reply is drafted", log, StringComparison.Ordinal);
    }
}
