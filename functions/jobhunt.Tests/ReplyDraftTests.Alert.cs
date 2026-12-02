using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A job-alert blast gets no reply item: Phil @ ZipRecruiter's "STEVEN, I think this job might be right for you!" of 11/20
/// (Gmail 1a1fb0586e663d41) and 11/21 (1a20004c7db39ea5) each became a reply item whose own draft said not to send, and both
/// reached Steve's card. The subjects are copied as they came and the bodies are trimmed copies with the links cut; the
/// recruiter and the tracker rows are made up.
/// </summary>
public sealed partial class ReplyDraftTests
{
    private const string ZipSubject = "STEVEN, I think this job might be right for you!";

    private const string GoldmanCard = "<https://www.ziprecruiter.com/km/AAEk?tsid=111000277> Hi STEVEN, I recently found a Application Programmer Developer job at Goldman Edwards, Inc. for you! I think you'd be a great fit for it. If it looks right for you, take a look at the job details or go ahead and apply now to get a head start. Application Programmer Developer <https://www.ziprecruiter.com/km/AAFm?tsid=111000277> * Goldman Edwards, Inc. * Washington, DC • Remote * Full-time * 1-Click Apply <https://www.ziprecruiter.com/km/AAFi?tsid=111000277> View Details <https://www.ziprecruiter.com/km/AAFm?tsid=111000277> View More Jobs <https://www.ziprecruiter.com/km/AAEJ?tsid=111000277> Phil Your Career Advisor Get Hired Faster Download the free iOS or Android app and search millions of jobs from anywhere.";

    private const string SoftmaxCard = "<https://www.ziprecruiter.com/km/AAGe?tsid=111000289> Hi STEVEN, Here's a NEW job at Softmax. I wanted to get it in front of you ASAP to help you get a jumpstart on the competition. If you like what you see, go ahead and view the details! Senior .Net Developer <https://www.ziprecruiter.com/km/AAHG?tsid=111000289> * Softmax * Washington, DC • On-site * $70/hr * Contractor * Be Seen First New 1-Click Apply <https://www.ziprecruiter.com/km/AAFe?tsid=111000289> View Details <https://www.ziprecruiter.com/km/AAHG?tsid=111000289> View More Jobs <https://www.ziprecruiter.com/km/AAEZ?tsid=111000289> Phil Your Career Advisor ZipRecruiter, Inc. © All Rights Reserved Worldwide. Questions? Visit our Help Center. Unsubscribe from these emails?";

    [Theory]
    [InlineData(ZipSubject, GoldmanCard, "a job-alert blast")]
    [InlineData(ZipSubject, SoftmaxCard, "a job-alert blast")]
    [InlineData("Senior .NET Developer at Softmax", SoftmaxCard, "a job-alert blast")]
    [InlineData("A job for you", "Hi Steve, a contract role at Northwind came in today.", "a job-alert blast")]
    [InlineData("A job for you", "Hi Steve, are you open to a call Thursday about a remote role at Northwind?", null)]
    [InlineData("Remote .NET Lead", "Hi Steve, the role is below. Apply Now <https://jobs.example.com/a?b=1> View Details <https://jobs.example.com/d?e=2> Let me know if you have time Thursday.", null)]
    [InlineData("Re: Staff Software Engineer - Web", "Thanks Steve, do you have time Thursday?", null)]
    [InlineData("Interview availability", "The role pays $185,000 to $210,000. Could we set up a call?", null)]
    public void A_job_card_or_a_might_be_right_for_you_subject_that_asks_nothing_is_an_alert(string subject, string text, string? alert) =>
        Assert.Equal(alert, ReplyDraft.Alert(subject, text));

    [Fact]
    public async Task Neither_ZipRecruiter_blast_nor_a_card_from_a_tracker_domain_gets_an_item()
    {
        using var scratch = new Scratch();
        scratch.Master("3500,Phil,ZipRecruiter,Email,11/18/2026,phil@ziprecruiter.com,JOB ALERT\r\n"
            + "3510,Jo Alerts,Northwind Staffing,Email,11/19/2026,jo@northwindstaffing.com,INBOUND\r\n" + Tracker);
        var inbox = new Inbox([
            new Mail1("1a1fb0586e663d41", "1a1fb0586e663d41", "Phil @ ZipRecruiter <phil@ziprecruiter.com>", ZipSubject, Now.AddMinutes(-7), GoldmanCard),
            new Mail1("1a20004c7db39ea5", "1a20004c7db39ea5", "Phil @ ZipRecruiter <phil@ziprecruiter.com>", ZipSubject, Now.AddMinutes(-6), SoftmaxCard),
            new Mail1("n5", "u5", "Jo Alerts <jo@northwindstaffing.com>", "Senior .Net Developer at Softmax", Now.AddMinutes(-5), SoftmaxCard),
            .. Mails(),
        ]);

        await new ReplyDrafts(scratch.Store, inbox, null, new Fixed(Now)).RunAsync(CancellationToken.None);

        Assert.False(scratch.Has("dispatch/ready/12-replydraft-1a1fb0586e663d41.md"));
        Assert.False(scratch.Has("dispatch/ready/12-replydraft-1a20004c7db39ea5.md"));
        Assert.False(scratch.Has("dispatch/ready/12-replydraft-n5.md"));
        Assert.False(scratch.Has(ReplyDraft.Marker("n5")));
        Assert.True(scratch.Has("dispatch/ready/12-replydraft-m1.md"));
        string log = scratch.Text(ReplyDraft.Log);
        Assert.Contains("skipped 1a1fb0586e663d41: a job board's or an ATS's mail, no reply is drafted", log, StringComparison.Ordinal);
        Assert.Contains("skipped 1a20004c7db39ea5: a job board's or an ATS's mail, no reply is drafted", log, StringComparison.Ordinal);
        Assert.Contains("skipped n5: a job-alert blast, no reply is drafted", log, StringComparison.Ordinal);
    }
}
