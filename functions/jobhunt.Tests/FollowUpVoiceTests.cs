using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// No automatic follow-up talks about Steve in the third person or carries an internal note: the topic clause that
/// says he, his, Steve or why a role was declined is refused at the import, the reconnect's send and draft, its retry,
/// its bounce resend, the dry run, the week's follow-up and Monday's LinkedIn drafts, and a stored clause that now
/// fails is listed again for a new one. A dated hold in networklog/holds.tsv keeps a person from every automatic
/// email until its Central day, then lets the row through.
/// </summary>
public sealed class FollowUpVoiceTests : IDisposable
{
    /// <summary>The clause behind the 12/21 email to Tanisha Systems, as the template carried it.</summary>
    private const string Shivam = "the hybrid California technical lead role he passed on";

    /// <summary>The clause behind the 12/14 email to Tanisha Systems.</summary>
    private const string Komal = "the junior full-stack opening he passed on for Lead and Staff work";

    private const string Refused = "third person or internal note";

    private readonly ReconnectWorld _w = new();

    public void Dispose() => _w.Dispose();

    [Theory]
    [InlineData(Shivam)]
    [InlineData(Komal)]
    [InlineData("the platform lead role Steve was weighing")]
    [InlineData("the staff role Steven asked about")]
    [InlineData("the Stout referral to the data team")]
    [InlineData("the role the candidate asked about")]
    [InlineData("the architect role that was not a fit")]
    [InlineData("the contract offer that came in below range")]
    [InlineData("the lead role and his move to Austin")]
    [InlineData("the offer he turned down in October")]
    [InlineData("the staff role, which was declined")]
    [InlineData("the lowball offer from the platform team")]
    [InlineData("the platform role you rejected in October")]
    [InlineData("the team lead role HIM and the panel discussed")]
    public void A_clause_about_Steve_or_why_a_role_was_declined_is_refused(string line) =>
        Assert.Equal(Refused, TopicLineRule.Fails(line, "Re: Platform role"));

    [Theory]
    [InlineData("the Remote Staff Software Engineer role")]
    [InlineData("the platform consolidation on .NET 10")]
    [InlineData("the shipping team in Chester and their history")]
    [InlineData("the theme of the Helm charts rewrite")]
    public void A_clause_that_names_only_the_role_or_subject_passes(string line) =>
        Assert.Null(TopicLineRule.Fails(line, "Re: Platform role"));

    [Fact]
    public void Both_real_sentences_are_refused_as_the_rendered_reconnect_carries_them()
    {
        foreach (string clause in new[] { Shivam, Komal })
        {
            var mail = ReconnectTemplate.Render("Shivam", clause, "Re: Technical lead", ReconnectQuestion.Remote, "Q7K2PX");
            Assert.Contains($"since we talked about {clause}.", mail.Text, StringComparison.Ordinal);
            Assert.Contains("voice", ReconnectTemplate.Check(mail, "Q7K2PX"));
        }
        var fine = ReconnectTemplate.Render("Shivam", "the Remote Staff Software Engineer role", "Re: Technical lead", ReconnectQuestion.Remote, "Q7K2PX");
        Assert.DoesNotContain("voice", ReconnectTemplate.Check(fine, "Q7K2PX"));
    }

    [Fact]
    public async Task A_stored_line_that_now_fails_does_not_send_and_is_listed_in_topics_needed_as_a_fix()
    {
        await _w.AddAsync(ReconnectWorld.Due("shivam@tanisha.example.com", 1, company: "Tanisha", first: "Shivam") with { TopicLine = Shivam });

        var result = await _w.MondayAsync(SendMode.On);

        Assert.Empty(_w.Mail.Sent);
        Assert.Empty(_w.Drafts.Written);
        Assert.Contains($"shivam@tanisha.example.com: topic: {Refused}", result.Failed);
        var needed = NetworkFiles.TopicsNeededText(await _w.Rows.OpenAsync(CancellationToken.None), ReconnectWorld.Monday).Split('\n');
        var line = Assert.Single(needed, l => l.StartsWith("shivam@tanisha.example.com\t", StringComparison.Ordinal));
        Assert.Contains("\tfix", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_dry_run_holds_a_stored_line_that_now_fails()
    {
        var row = await _w.AddAsync(ReconnectWorld.Due("komal@tanisha.example.com", 1, company: "Tanisha", first: "Komal") with { TopicLine = Komal });
        _w.Write(NetworkFiles.WouldSendsIndex(ReconnectWorld.Day), $"{row.ThreadIds[0]}.html\tKomal Lee\t{row.Email}\tRe: Platform role\n");

        var result = await new ReconnectDryRun(_w.Rows, _w.Gmail, _w.Share).RunAsync([ReconnectWorld.Day], morning: true, ReconnectWorld.Monday.AddHours(4), CancellationToken.None);

        Assert.Equal([$"topic: {Refused}"], Assert.Single(result.Rows).Reasons);
    }

    [Fact]
    public async Task A_bounce_resend_with_a_failing_stored_line_sends_nothing()
    {
        var row = await _w.AddAsync(ReconnectWorld.Due("shivam@tanisha.example.com", 1, company: "Tanisha", first: "Shivam") with { TopicLine = Shivam });

        bool went = await _w.Reconnects(SendMode.On, ReconnectWorld.Monday).ResendAsync(ReconnectWorld.Day, row with { Email = "s.srivastava@tanisha.example.com" }, ReconnectQuestion.Remote, CancellationToken.None);

        Assert.False(went);
        Assert.Empty(_w.Mail.Sent);
    }

    [Fact]
    public async Task A_second_miss_with_a_failing_stored_line_writes_no_draft_and_closes_the_row()
    {
        var tuesday = ReconnectWorld.Monday.AddDays(1);
        await _w.AddAsync(ReconnectWorld.Due("shivam@tanisha.example.com", 1, company: "Tanisha", first: "Shivam") with
        {
            TopicLine = Shivam, State = ConversationState.Drafted, DraftId = Reconnects.RetryPending, DraftedAt = tuesday.AddHours(-2), DraftChannel = Channel.Email,
        });

        var settled = await _w.Reconnects(SendMode.On, tuesday).SettleAsync(new DateOnly(2026, 11, 24), await _w.Rows.OpenAsync(CancellationToken.None), tuesday, CancellationToken.None);

        Assert.Empty(_w.Drafts.Written);
        Assert.Empty(_w.Mail.Sent);
        Assert.Equal([$"shivam@tanisha.example.com: sent twice, not in Sent; topic: {Refused}"], settled.Failed);
        Assert.Equal(ConversationState.Closed, _w.Rows.Store["shivam@tanisha.example.com"].State);
    }

    [Fact]
    public async Task The_import_refuses_the_clause_and_keeps_the_stored_line()
    {
        await _w.AddAsync(ReconnectWorld.Due("komal@tanisha.example.com", 1, company: "Tanisha", first: "Komal"));
        _w.Write($"nightly/2026-11-23/0400-reply-opus/{TopicImport.FileName}", $"komal@tanisha.example.com\t{Komal}\n");

        var result = await new TopicImport(_w.Rows, _w.Share).RunAsync(ReconnectWorld.Day, CancellationToken.None);

        Assert.Equal([$"komal@tanisha.example.com: {Refused}"], result.Refused);
        Assert.Equal("the platform consolidation on .NET 10", _w.Rows.Store["komal@tanisha.example.com"].TopicLine);
    }

    [Fact]
    public void The_holds_file_reads_key_date_and_why_and_a_missing_file_holds_nothing()
    {
        var holds = DatedHolds.Read("# PersonKey\tuntil\twhy\nEGeise@PrestigeStaffing.com\tuntil 2027-01-29\tSteve 12/22: after new year\nleyton@x.example.com\t2027-01-08\tholiday\n\nbad line\n");
        Assert.Equal([("egeise@prestigestaffing.com", new DateOnly(2027, 1, 29)), ("leyton@x.example.com", new DateOnly(2027, 1, 8))], holds.Select(h => (h.PersonKey, h.Until)));
        Assert.Empty(DatedHolds.Read(string.Empty));
        var row = ReconnectWorld.Due("egeise@prestigestaffing.com", 1);
        Assert.NotNull(DatedHolds.For(row, holds, new DateOnly(2027, 1, 28)));
        Assert.Null(DatedHolds.For(row, holds, new DateOnly(2027, 1, 29)));
    }

    [Fact]
    public async Task A_hold_before_its_date_holds_the_reconnect_and_on_its_date_lets_it_through()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        _w.Write(DatedHolds.Path, "pat@acme.example.com\tuntil 2026-11-24\tholidays\n");

        var held = await _w.MondayAsync(SendMode.On);

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, held.Held.GetValueOrDefault(DatedHolds.Reason));
        Assert.Equal(ConversationState.Open, _w.Rows.Store["pat@acme.example.com"].State);

        _w.Write(DatedHolds.Path, "pat@acme.example.com\tuntil 2026-11-23\tholidays\n");
        await _w.MondayAsync(SendMode.On);

        Assert.Single(_w.Mail.Sent);
    }

    [Fact]
    public async Task A_hold_before_its_date_holds_the_week_follow_up_and_on_its_date_lets_it_through()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 5, 0, TimeSpan.Zero);
        var row = new Conversation
        {
            Id = 7, PersonKey = "ben.nagrani@meridianlink.com", FirstName = "Ben", FullName = "Ben Nagrani", Company = "meridianlink", CompanyKey = "meridianlink.com",
            Email = "ben.nagrani@meridianlink.com", Source = "gmail", ThreadIds = ["t-ben"], FirstTwoWayAt = now.AddDays(-12), LastChannel = Channel.Email,
            LastSubject = "Follow up from MeridianLink", LastOutboundAt = now.AddDays(-7).AddMinutes(-31), LastInboundAt = now.AddDays(-7),
        };
        await _w.Rows.UpsertAsync(row, now, CancellationToken.None);
        _w.Thread("t-ben", "Follow up from MeridianLink",
            new ThreadMessage("Steven Stout <stevenstout11@gmail.com>", row.LastOutboundAt!.Value, true, false, "Ben, the updated plan is attached.", row.Email!, "<s-plan@gmail.com>"),
            new ThreadMessage("Ben Nagrani <Ben.Nagrani@meridianlink.com>", row.LastInboundAt!.Value, false, false, "I will share these with Orlando.", "stevenstout11@gmail.com", "<b-o@meridianlink.com>"));
        _w.Write(WeekFiles.Topics, "ben.nagrani@meridianlink.com\tthe Remote Staff Software Engineer role\n");
        _w.Write(DatedHolds.Path, "Ben.Nagrani@meridianlink.com\tuntil 2026-12-19\tholidays\n");
        var week = new WeekFollowUps(_w.Rows, _w.Gmail, _w.Drafts, _w.Share, new NetworkFakes.FixedTime(now));

        var held = await week.RunAsync(WeekMode.On, new DateOnly(2026, 12, 18), await _w.Rows.OpenAsync(CancellationToken.None), now, CancellationToken.None);

        Assert.Empty(_w.Drafts.Written);
        Assert.Contains(held.Lines, l => l.Status == "skipped" && l.Detail.StartsWith("holds.tsv: until 2026-12-19", StringComparison.Ordinal));

        _w.Write(DatedHolds.Path, "ben.nagrani@meridianlink.com\tuntil 2026-12-18\tholidays\n");
        var through = await week.RunAsync(WeekMode.On, new DateOnly(2026, 12, 18), await _w.Rows.OpenAsync(CancellationToken.None), now, CancellationToken.None);

        Assert.Equal(1, through.Drafted);
    }

    [Fact]
    public async Task A_week_follow_up_with_a_failing_lane_topic_is_skipped()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 5, 0, TimeSpan.Zero);
        var row = new Conversation
        {
            Id = 8, PersonKey = "komal@tanisha.example.com", FirstName = "Komal", FullName = "Komal Lee", Company = "Tanisha", CompanyKey = "tanisha.example.com",
            Email = "komal@tanisha.example.com", Source = "gmail", ThreadIds = ["t-k"], FirstTwoWayAt = now.AddDays(-12), LastChannel = Channel.Email,
            LastSubject = "Full-stack opening", LastOutboundAt = now.AddDays(-7).AddMinutes(-31), LastInboundAt = now.AddDays(-7),
        };
        await _w.Rows.UpsertAsync(row, now, CancellationToken.None);
        _w.Thread("t-k", "Full-stack opening",
            new ThreadMessage("Steven Stout <stevenstout11@gmail.com>", row.LastOutboundAt!.Value, true, false, "Komal, thanks for the call.", row.Email!, "<s-k@gmail.com>"),
            new ThreadMessage("Komal Lee <komal@tanisha.example.com>", row.LastInboundAt!.Value, false, false, "Thanks, will keep you posted.", "stevenstout11@gmail.com", "<k-1@tanisha.example.com>"));
        _w.Write(WeekFiles.Topics, $"komal@tanisha.example.com\t{Komal}\n");

        var result = await new WeekFollowUps(_w.Rows, _w.Gmail, _w.Drafts, _w.Share, new NetworkFakes.FixedTime(now))
            .RunAsync(WeekMode.On, new DateOnly(2026, 12, 18), await _w.Rows.OpenAsync(CancellationToken.None), now, CancellationToken.None);

        Assert.Empty(_w.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Detail == $"topic: {Refused}");
    }
    [Fact]
    public async Task A_LinkedIn_row_with_a_failing_stored_line_is_not_queued_for_Monday()
    {
        var monday = new DateTimeOffset(2026, 11, 16, 13, 0, 0, TimeSpan.Zero);
        var row = new Conversation
        {
            Id = 9, PersonKey = "linkedin:komal", FirstName = "Komal", FullName = "Komal Lee", Company = "Tanisha", Channel = Channel.LinkedIn,
            ProfileUrl = "https://www.linkedin.com/in/komal/", Source = "20261020-120000Z-server6am.tsv", ThreadIds = ["2-k=="],
            FirstTwoWayAt = monday.AddDays(-40), LastInboundAt = monday.AddDays(-26), LastOutboundAt = monday.AddDays(-25), LastChannel = Channel.LinkedIn, TopicLine = Komal,
        };
        await _w.Rows.UpsertAsync(row, monday, CancellationToken.None);

        var result = await new MondayDrafts(_w.Rows, _w.Gmail, _w.Drafts, _w.Share, new NetworkFakes.Blog())
            .RunAsync(NetworkMode.On, new DateOnly(2026, 11, 16), await _w.Rows.OpenAsync(CancellationToken.None), monday, CancellationToken.None);

        Assert.Equal((0, 1), (result.Drafted, result.RenderFailed));
        Assert.Equal([$"linkedin:komal: topic: {Refused}"], result.Failed);
        Assert.Empty(_w.Read("networklog/linkedin-queue-2026-11-16.md"));
    }
}
