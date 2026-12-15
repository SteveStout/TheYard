namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87 item 5's written reason, as the fifteenth of December ran it (J:\dispatch\heal-fixtures\30-heal-paired-dark-20261215.txt):
/// the apply list held one role, Ripple's Manager, Software Engineering - Payments. The feed found no LinkedIn copy of
/// the posting, no hiring manager, and RULE 73's leader already Pending since 12/2, so it queued nobody and answered
/// "Ripple: no person found (...)" in its rows, as FEED-LANE.md input 0 asks. The program wrote its DONE note with
/// none of the model's rows, so the 07:10 paired count read "no line naming it in the day's invites or feed notes" and
/// opened a code heal for a role that had been worked. Mocks only (RULE 79).
/// </summary>
public sealed class UnpairedRoleTests
{
    private const string FeedFolder = "nightly/2026-11-03/0600-feed-opus-5-5";

    [Fact]
    public async Task An_apply_list_role_the_feed_queued_nobody_for_is_named_in_the_feed_s_note_with_the_model_s_reason()
    {
        var probe = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        DayReads probeReads = await new DayReader(probe.Share).ReadAsync(DateOnly.FromDateTime(Morning.At.UtcDateTime), default);
        var builder = new WorklistBuilder(probe.Share, probe.Minter, new FakeProse(), probe.Resumes, probe.Config);
        ApplyListRow role = (await builder.ApplyListAsync(probeReads, null, dry: false, default))[0];
        string answer = $$"""{"rows":[{"row":1,"outcome":"skipped","reason":"{{role.Company}}: no person found (no LinkedIn copy of the posting; hiring_manager cell empty; RULE 73 leader Kunal Ahluwalia left out: Pending, tracker Count 4139)","person":"Kunal Ahluwalia","title":"Payments","profile_url":"https://www.linkedin.com/in/kunal/","evidence":null},{"row":2,"outcome":"skipped","reason":"Weave: Abhi Sharma moved","person":"Abhi Sharma","title":"CPTO","profile_url":"https://www.linkedin.com/in/abhi/","evidence":null}],"live_invite_count":null,"stop_condition":"none","stop_detail":null,"stop_screenshot":null}""";

        var morning = new Morning(request => request.Arguments.Any(argument => argument.Contains("FEED-LANE.md", StringComparison.Ordinal))
            ? new ClaudeRun(0, false, ResultLine.With(answer))
            : new ClaudeRun(0, false, ResultLine.Empty));
        morning.Config.Lanes["feed"].Enabled = true;
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Feed), default);

        string done = morning.Share.Files[$"{FeedFolder}/DONE.md"];
        string line = Assert.Single(done.Split('\n'), text => text.StartsWith("- NO PAIRED PERSON: " + role.Company + ":", StringComparison.Ordinal));
        Assert.Contains("no person found (no LinkedIn copy of the posting;", line, StringComparison.Ordinal);
        Assert.Contains("Kunal Ahluwalia left out: Pending, tracker Count 4139", line, StringComparison.Ordinal);
        Assert.EndsWith($"Role: {role.Title}.", line.TrimEnd('\r'), StringComparison.Ordinal);
        Assert.DoesNotContain("NO PAIRED PERSON: Weave", done, StringComparison.Ordinal);
    }

    [Fact]
    public void A_role_with_a_queued_person_is_paired_and_one_the_model_never_named_says_so()
    {
        ApplyListRow ripple = new("Ripple", "Manager, Software Engineering - Payments", "https://job-boards.greenhouse.io/embed/job_app?for=ripple&token=7786561", 6, string.Empty);
        ApplyListRow acme = new("Acme", "Staff Engineer", "https://jobs.lever.co/acme/1", 7, string.Empty);
        ApplyListRow beta = new("Beta", "Director, Engineering", "https://jobs.lever.co/beta/2", 8, string.Empty);
        FeedCandidate queued = FeedQueue.Parse("""[{"person":"Ann Lee","company":"Acme","seat":"VP","action":"invite","text":"x"}]""")[0];
        Dropped gated = new("Bo Day, Beta", "already invited in 30 days");

        IReadOnlyList<string> lines = FeedLane.Unpaired([ripple, acme, beta], [queued], [gated], null);

        Assert.Equal(
            [
                "NO PAIRED PERSON: Ripple: the model's result names no row for it. Role: Manager, Software Engineering - Payments.",
                "NO PAIRED PERSON: Beta: the gates left out Bo Day, Beta (already invited in 30 days). Role: Director, Engineering.",
            ],
            lines);
    }
}
