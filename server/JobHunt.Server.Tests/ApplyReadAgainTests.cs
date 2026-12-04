namespace JobHunt.Server.Tests;

/// <summary>
/// heal-server6am-apply-dark-20261204: the 4 December apply morning sent nothing. Its worklist held three rows, and two of
/// them, Axon and Anduril, were forms the lane had skipped every morning since 28 November (nightly/apply-skipped.tsv).
/// Each had a "no banked answer" skip dated on or before 30 November, the day standard-answers.md last changed, so
/// <see cref="ApplySkips.Answered"/> put them back as maybe answered now, although the lane had read both forms again
/// after the change, against the bank as it stands, and skipped them again. A posting comes back for a changed bank only
/// when no skip after the change says the bank still does not answer it. The share is in memory (RULE 79).
/// </summary>
public sealed class ApplyReadAgainTests
{
    private const string Folder = "nightly/2026-11-03/0600-apply-sonnet-5-5";

    private const string DentalLink = "https://job-boards.greenhouse.io/acmedental/jobs/6222461004";

    private const string Axon = "https://job-boards.greenhouse.io/axon/jobs/8199185003";

    private const string Anduril = "https://job-boards.greenhouse.io/andurilindustries/jobs/5303810007";

    // nightly/apply-skipped.tsv lines 27, 28, 33, 35, 36, 38, 46, 47, 55, 56 and 57, the week the 4 December run read,
    // with the reasons cut short.
    private const string Week = $"""
        {Anduril}	2026-11-28	no banked answer: export controls 'protected individual', country of birth
        {Axon}	2026-11-28	no banked answer: Prohibited Possessor and Federal Firearms Licensee questionnaires
        {Axon}	2026-11-29	signature page: required attestations (Prohibited Possessor Questionnaire acknowledgment)
        {Anduril}	2026-11-29	no banked answer: required export-controls protected-individual question, country of birth
        {Axon}	2026-11-30	no banked answer: Axon form has a Prohibited Possessor / firearms questionnaire
        {Anduril}	2026-11-30	no banked answer: Anduril form asks country of birth, countries of citizenship with dates
        {Axon}	2026-12-01	signature page: Prohibited Possessor Questionnaire acknowledgment attesting answers are truthful
        {Anduril}	2026-12-01	no banked answer: required country of birth, countries of citizenship and permanent residency
        {Axon}	2026-12-02	signature page: required acknowledgment of the Prohibited Possessor Questionnaire
        {Axon}	2026-12-03	signature page: Axon requires an acknowledgment that the Prohibited Possessor Questionnaire was answered truthfully
        {Anduril}	2026-12-03	no banked answer: Anduril requires country of birth, all countries of citizenship and permanent residency

        """;

    private static ClaudeRun Quiet(ClaudeRequest request) => new(0, false, ResultLine.Empty);

    private static async Task<Morning> RunAsync(string table, DateTimeOffset answersChanged)
    {
        var morning = new Morning(Quiet);
        morning.Share.Files[WritePolicy.SkipsTable] = table;
        morning.Share.Files["standard-answers.md"] = "bank";
        morning.Share.Changed["standard-answers.md"] = answersChanged;
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Apply), default);
        return morning;
    }

    [Fact]
    public void The_4_December_week_puts_neither_Axon_nor_Anduril_back()
    {
        Assert.Empty(ApplySkips.Answered(Week.Replace("\r", string.Empty, StringComparison.Ordinal), new DateOnly(2026, 12, 4), new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void A_posting_skipped_unbanked_only_before_the_change_still_comes_back()
    {
        string table = $"{Anduril}\t2026-11-28\tno banked answer: country of birth\n{Anduril}\t2026-11-29\tno banked answer: country of birth\n";
        Assert.Equal([ApplySkips.Key(Anduril)], ApplySkips.Answered(table, new DateOnly(2026, 12, 4), new DateOnly(2026, 11, 30)));
    }

    [Theory]
    [InlineData("no banked answer: outside employment intent question, read again")]
    [InlineData("signature page: an attestation the answers are truthful")]
    public async Task A_form_skipped_again_after_the_change_stays_off_the_list(string again)
    {
        Morning morning = await RunAsync(
            $"{DentalLink}\t2026-11-01\tno banked answer: outside employment intent question\n{DentalLink}\t2026-11-02\t{again}\n",
            new DateTimeOffset(2026, 11, 1, 16, 16, 0, TimeSpan.Zero));
        Assert.DoesNotContain("Acme Dental", morning.Share.Files[$"{Folder}/worklist.tsv"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_same_form_with_no_skip_after_the_change_comes_back()
    {
        Morning morning = await RunAsync(
            $"{DentalLink}\t2026-11-01\tno banked answer: outside employment intent question\n",
            new DateTimeOffset(2026, 11, 1, 16, 16, 0, TimeSpan.Zero));
        Assert.Contains("Acme Dental", morning.Share.Files[$"{Folder}/worklist.tsv"], StringComparison.Ordinal);
    }
}
