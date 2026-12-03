using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// What makes a message a rejection (AtsRules.Kind): a decision already made, never a sentence on what happens if Steve
/// is not chosen. Count 3804 (11/19) was Delinea's receipt, logged as a rejection on its "If you are not selected for
/// this position", which closed a live application in every later reading. The receipt is its text as it arrived; the
/// three rejections are made up in the shape of the ones the tracker logged for A Place for Mom (3627), PointClickCare
/// (3764) and Affirm (3799), each a decision with a conditional sentence beside it.
/// </summary>
public sealed class AtsDecisionWordingTests
{
    private const string Delinea = "Hi Steven, Thank you for applying for the Director, People Business Partner - Product, Technology & AI at Delinea. We will review your application soon and will reach out directly if your skills seem to be a great match for the role. If you are among the candidates selected for an interview, you will receive an email from one of our recruiters to determine next steps. If you are not selected for this position, keep an eye on our https://delinea.com/careers as we're growing quickly and will be opening additional opportunities in the near future. We know you have many choices for your next career move, and we appreciate your interest in Delinea! Best, The Delinea Talent Acquisition Team";

    private const string APlaceForMom = "Hi Steven, Thank you for your interest in the Director of Engineering role at A Place for Mom. After careful review, we have decided to move forward with other candidates whose experience more closely matches our needs. If another role opens that fits your background, we encourage you to apply.";

    private const string PointClickCare = "Dear Steven, Thank you for applying to PointClickCare. Unfortunately, we will not be moving forward with your application at this time. Should a role open that matches your experience, we will reach out.";

    private const string Affirm = "Hi Steven, Thanks for your interest in Affirm and for taking the time to apply. After reviewing your application, the team has decided to pursue other candidates for this role. We may keep your information on file in case anything changes.";

    private static InboxMessage Mail(string text, string subject, string from) =>
        new("1a1f60a89759f68d", "t-1", from, subject, new DateTimeOffset(2026, 11, 19, 23, 0, 47, TimeSpan.Zero), text);

    [Fact]
    public void Delineas_receipt_is_a_receipt_and_rests_on_its_application_with_no_rejection_row()
    {
        var mail = Mail(Delinea, "Thank you for your Application!", "Delinea Hiring Team <no-reply@ashbyhq.com>");
        Assert.Equal(AtsKind.Receipt, AtsRules.Kind(mail));
        string[] applied = ["3800", "NA", "Delinea", "Ashby", "11/19/2026", "", "SUBMITTED by Claude: Director, People Business Partner (Ashby), remote US"];
        var decision = AtsRules.Decide(mail, ["Delinea Hiring Team <no-reply@ashbyhq.com>"], [applied]);
        Assert.Equal((AtsKind.Receipt, AtsAction.ArchiveOnly, "3800"), (decision.Kind, decision.Action, decision.RestsOn));
        Assert.Null(decision.Row);
    }

    [Theory]
    [InlineData(APlaceForMom, "A Place for Mom", "Your application to A Place for Mom")]
    [InlineData(PointClickCare, "PointClickCare", "Your application with PointClickCare")]
    [InlineData(Affirm, "Affirm", "Thank you for your interest in Affirm")]
    public void A_decision_made_is_still_a_rejection_beside_a_conditional_sentence(string text, string company, string subject)
    {
        var mail = Mail(text, subject, company + " <no-reply@us.greenhouse-mail.io>");
        Assert.Equal(AtsKind.Rejection, AtsRules.Kind(mail));
        Assert.StartsWith("REJECTION, generic", AtsRules.Decide(mail, ["x <no-reply@us.greenhouse-mail.io>"], [["3700", "NA", company, "Greenhouse", "11/10/2026", "", "SUBMITTED by Claude"]]).Row![5], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Thank you for applying. We have received your application. If you are not a match for this role, we will keep your resume on file.")]
    [InlineData("Thank you for applying. We received your application. Should we decide to move forward with other candidates, we will let you know.")]
    [InlineData("Thank you for applying. We received your application; candidates who are not selected will hear from us within two weeks.")]
    [InlineData("Thank you for your application. We will review your application, and other candidates, over the next two weeks.")]
    public void Conditional_or_future_wording_is_never_a_rejection(string text) =>
        Assert.NotEqual(AtsKind.Rejection, AtsRules.Kind(Mail(text, "Your application", "Acme <no-reply@us.greenhouse-mail.io>")));

    [Theory]
    [InlineData("Unfortunately, you were not selected for the role.")]
    [InlineData("We regret to inform you that the position has been filled.")]
    [InlineData("We have decided to move forward with other candidates, but if another role opens we will reach out.")]
    public void A_past_tense_decision_is_a_rejection_even_when_a_condition_follows_it(string text) =>
        Assert.Equal(AtsKind.Rejection, AtsRules.Kind(Mail(text, "Your application", "Acme <no-reply@us.greenhouse-mail.io>")));

    [Fact]
    public void A_decision_in_Steves_favour_is_not_a_rejection() =>
        Assert.NotEqual(AtsKind.Rejection, AtsRules.Kind(Mail("Thank you for applying. We have decided to move forward with your application and will be in touch.", "Next steps", "Acme <no-reply@us.greenhouse-mail.io>")));
}
