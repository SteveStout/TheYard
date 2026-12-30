namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87's email leg (answer A12) on the second of December's three applications, mocks only: a tier 2 remote role
/// whose poster the feed read today gets one row through the helpers; tier 3, an onsite role, a role with no poster and
/// an application that did not verify each get a reason line. Nothing calls Hunter or writes a contact file (RULE 79).
/// </summary>
public sealed class EmailLegTests
{
    private static readonly DateOnly Day = new(2026, 12, 2);

    private const string Pomelo = "https://jobs.ashbyhq.com/pomelo-care/2943fd54-30fc-4953-9ea2-bcb580521942";

    private static WorkRow Apply(string company, string url, int? match, bool? remote) =>
        new(1, string.Empty, company, WorkAction.Apply, string.Empty, string.Empty, url, "JOBS-2026-12-02.md:13", Role: company + " Staff Engineer", Pair: Pairing.ApplicationMark(match), Remote: remote);

    private static QueueBlock Poster(string company, string posting, string key = "pomelocare.com") =>
        new(4, "Kevin Hobson", company, WorkAction.Invite, "x", "QUEUE-hotmgr-2026-12-02.md:40", "A", "https://www.linkedin.com/in/kevinhobson/", Slot: Pairing.Poster, Posting: posting, Match: 7, Seat: "VP Engineering", CompanyKey: key);

    [Fact]
    public void The_plan_writes_a_row_only_for_a_verified_remote_tier_1_or_2_role_with_today_s_poster()
    {
        var steps = EmailLeg.Plan(
            [
                (Apply("Pomelo Care", Pomelo, 7, true), true),
                (Apply("OpenGov", "https://jobs.ashbyhq.com/opengov/b36c", 5, false), true),
                (Apply("VidMob", "https://jobs.ashbyhq.com/Vidmob/6fb3", 8, true), true),
                (Apply("Hybridco", "https://jobs.lever.co/hybridco/1", 9, false), true),
                (Apply("Shaky", "https://jobs.lever.co/shaky/1", 9, true), false),
            ],
            [Poster("Pomelo Care", Pomelo), Poster("Hybridco", "https://jobs.lever.co/hybridco/1"), Poster("Old", "https://jobs.lever.co/old/1") with { Source = "QUEUE-hotmgr-2026-11-30.md:7" }],
            Day);

        PairedContact contact = Assert.IsType<PairedContact>(steps[0].Contact);
        Assert.Equal(("pomelocare.com", "Kevin Hobson", "VP Engineering", "https://www.linkedin.com/in/kevinhobson/", "paired-20261202"), (contact.CompanyKey, contact.Person, contact.Title, contact.Profile, contact.Lane));
        Assert.StartsWith("tier 3 (MATCH 5)", steps[1].Reason, StringComparison.Ordinal);
        Assert.StartsWith("no poster the feed read live today", steps[2].Reason, StringComparison.Ordinal);
        Assert.Contains("Templates A v2 and A v3 say Remote", steps[3].Reason, StringComparison.Ordinal);
        Assert.Equal("the application did not verify", steps[4].Reason);
    }

    [Fact]
    public async Task The_run_writes_one_line_an_application_and_says_late_after_07_55()
    {
        var share = new MemoryShare();
        share.Files["Job_Hunt_Tracker.csv"] = Fixture.Read("tracker.csv");
        foreach ((string file, string fixture) in new[] { ("outreach-limits.md", "limits.md"), ("CONVENTIONS.md", "conventions.md"), ("systemRules.md", "rules.md"), ("responders.md", "responders.md") })
        {
            share.Files[file] = Fixture.Read(fixture);
        }
        share.Files["BLACKLIST.md"] = BlacklistTests.File;
        share.Files["linkedin-proof/QUEUE-hotmgr-2026-12-02.md"] = "### 4. Kevin Hobson, Pomelo Care (VP Engineering). Code [code].\n- Seat: VP Engineering\n- Profile: https://www.linkedin.com/in/kevinhobson/\n- Hot: A\n"
            + $"- Slot: poster\n- Posting: {Pomelo}\n- Match: 7 remote\n- Company key: pomelocare.com\n\n```\nKevin,\n\nHi.\n```\n";
        var emails = new Helpers();
        var time = new FixedTime(new DateTimeOffset(2026, 12, 2, 13, 10, 0, TimeSpan.Zero));
        var start = new LaneStart(Lane.Apply, Day, false, null, []);
        SendRecord Sent(WorkRow row) => new(row, new RowResult(1, "sent", null, null, row.Role, row.Url, null), string.Empty, [], "claude-sonnet-5-5", string.Empty);
        var lines = new List<string>();

        await EmailLegRun.WriteAsync(share, emails, start, [Sent(Apply("Pomelo Care", Pomelo, 7, true)), Sent(Apply("OpenGov", "https://jobs.ashbyhq.com/opengov/b36c", 5, false))], lines, time, default);
        time.Now = time.Now.AddHours(1);
        await EmailLegRun.WriteAsync(share, emails, start, [Sent(Apply("Pomelo Care", Pomelo, 7, true))], lines, time, default);
        await EmailLegRun.WriteAsync(share, emails, start with { Dry = true }, [Sent(Apply("Pomelo Care", Pomelo, 7, true))], lines, time, default);

        Assert.True(emails.Asked.Count == 2, string.Join(" || ", lines));
        Assert.Equal("EMAIL LEG: Pomelo Care: Kevin Hobson (VP Engineering), WRITTEN Pomelo Care: Kevin Hobson, VP Engineering, code abc123.", lines[0]);
        Assert.Equal("EMAIL LEG: OpenGov: no row, tier 3 (MATCH 5): the poster on LinkedIn only.", lines[1]);
        Assert.EndsWith("late, written after 07:55 Central, so the next day's 08:00 pass sends it.", lines[2], StringComparison.Ordinal);
        Assert.Equal(3, lines.Count);
        Assert.DoesNotContain(lines, line => line.StartsWith("DEFECT", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_rejected_list_that_will_not_read_stops_the_leg_with_a_line_and_writes_nothing()
    {
        var memory = new MemoryShare();
        memory.Files["Job_Hunt_Tracker.csv"] = Fixture.Read("tracker.csv");
        foreach ((string file, string fixture) in new[] { ("outreach-limits.md", "limits.md"), ("CONVENTIONS.md", "conventions.md"), ("systemRules.md", "rules.md"), ("responders.md", "responders.md") })
        {
            memory.Files[file] = Fixture.Read(fixture);
        }
        memory.Files["BLACKLIST.md"] = BlacklistTests.File;
        memory.Files[RejectedPostings.Path] = RejectedPostings.Header + "\n";
        var emails = new Helpers();
        var lines = new List<string>();
        SendRecord Sent(WorkRow row) => new(row, new RowResult(1, "sent", null, null, row.Role, row.Url, null), string.Empty, [], "claude-sonnet-5-5", string.Empty);

        await EmailLegRun.WriteAsync(new Unreadable(memory, RejectedPostings.Path), emails, new LaneStart(Lane.Apply, Day, false, null, []), [Sent(Apply("Pomelo Care", Pomelo, 7, true))], lines, new FixedTime(new DateTimeOffset(2026, 12, 2, 13, 10, 0, TimeSpan.Zero)), default);

        Assert.Empty(emails.Asked);
        Assert.Equal(["EMAIL LEG: not run, the jobs lane's rejected list would not read: the share dropped"], lines);
    }

    private sealed class Unreadable(MemoryShare inner, string path) : IShare
    {
        public string Root => inner.Root;

        public string Full(string relative) => inner.Full(relative);

        public Task<string> ReadAsync(string relative, CancellationToken ct) => relative == path ? throw new IOException("the share dropped") : inner.ReadAsync(relative, ct);

        public Task<string> TailAsync(string relative, int bytes, CancellationToken ct) => inner.TailAsync(relative, bytes, ct);

        public Task<IReadOnlyList<ShareFile>> ListAsync(string folder, string pattern, CancellationToken ct) => inner.ListAsync(folder, pattern, ct);

        public Task<IReadOnlyList<string>> FoldersAsync(string folder, string pattern, CancellationToken ct) => inner.FoldersAsync(folder, pattern, ct);

        public Task<bool> ExistsAsync(string relative, CancellationToken ct) => inner.ExistsAsync(relative, ct);

        public Task WriteAsync(string relative, string text, CancellationToken ct) => inner.WriteAsync(relative, text, ct);

        public Task WriteNewAsync(string relative, string text, CancellationToken ct) => inner.WriteNewAsync(relative, text, ct);

        public Task AppendAsync(string relative, string text, CancellationToken ct) => inner.AppendAsync(relative, text, ct);

        public Task SetAsideAsync(string relative, string name, CancellationToken ct) => inner.SetAsideAsync(relative, name, ct);

        public Task CopyInAsync(string from, string relative, CancellationToken ct) => inner.CopyInAsync(from, relative, ct);
    }

    private sealed class Helpers : IPairedEmail
    {
        public List<PairedContact> Asked { get; } = [];

        public Task<string> WriteAsync(PairedContact contact, CancellationToken ct)
        {
            Asked.Add(contact);
            return Task.FromResult($"WRITTEN {contact.Company}: {contact.Person}, {contact.Title}, code abc123\n");
        }
    }
}
