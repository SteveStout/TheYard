using System.Reflection;
using Microsoft.Azure.Functions.Worker;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The 30-minute inbox pass (Steve's 2026-10-23 alpha goal): the leads harvest on harvests before it archives
/// and leaves anything it cannot read whole, the triage step hands the model only mail no triage run has
/// judged, and the pass runs every half hour. The alerts below are in the shape LinkedIn and Ladders send, with made-up
/// jobs; a Ladders alert carries the labels Gmail gave the real ones (CATEGORY_UPDATES, no INBOX).
/// </summary>
public sealed class InboxPassTests
{
    private static readonly DateTimeOffset Morning = new(2026, 10, 23, 14, 20, 0, TimeSpan.Zero);

    private const string Whole = "Your job alert for lead engineer\nManage your job alerts: https://www.linkedin.com/comm/jobs/alerts?x=1\n\nLead Engineer\nAcme\nUnited States (Remote)\nView job: https://www.linkedin.com/comm/jobs/view/111/?trk=x\n\n---------------------------------------------------------\n\nStaff Engineer\nGlobex\nToronto, ON\nView job: https://www.linkedin.com/comm/jobs/view/222/?trk=y\n";

    private const string Broken = "Your job alert for lead engineer\nManage your job alerts: https://www.linkedin.com/comm/jobs/alerts?x=1\n\nLead Engineer\nView job: https://www.linkedin.com/comm/jobs/view/333/?trk=z\n";

    private const string Empty = "Your job alert\n\nThere are no new jobs for this alert.\n";

    [Fact]
    public async Task On_writes_the_leads_then_archives_only_the_alerts_that_read_whole()
    {
        using var scratch = new Scratch();
        scratch.Master("");
        var inbox = new MemoryInbox(
            Alert("a1", "t1", Whole),
            Alert("a2", "t2", Broken),
            Alert("a3", "t3", Empty),
            Alert("a4", "t4", Whole.Replace("111", "444", StringComparison.Ordinal).Replace("222", "555", StringComparison.Ordinal)),
            new InboxMessage("p1", "t4", "Jane Doe <jane.doe@acme.example>", "Re: your alert", Morning, "a person in the alert's thread"));
        string line = await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(true, CancellationToken.None);
        Assert.Equal(["a1"], inbox.Archived);
        string leads = File.ReadAllText(Path.Combine(scratch.Root, "nightly", "leads-2026-10-23.md"));
        Assert.Contains("## a1 | LinkedIn digest, jobalerts-noreply@linkedin.com", leads, StringComparison.Ordinal);
        Assert.Contains("| Acme | Lead Engineer | United States (Remote) | https://www.linkedin.com/jobs/view/111/ | a1 | pass |", leads, StringComparison.Ordinal);
        Assert.Contains("| Globex | Staff Engineer | Toronto, ON | https://www.linkedin.com/jobs/view/222/ | a1 | no: outside the US: Toronto, ON |", leads, StringComparison.Ordinal);
        Assert.DoesNotContain("## a2", leads, StringComparison.Ordinal);
        Assert.DoesNotContain("## a4", leads, StringComparison.Ordinal);
        Assert.StartsWith("ON alerts 4,", line, StringComparison.Ordinal);
        Assert.Contains("harvested 1 to nightly/leads-2026-10-23.md, 1 archived and read back, 0 failed, 3 left", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_harvest_that_fills_its_cap_on_one_board_asks_no_other_board_for_none()
    {
        using var scratch = new Scratch();
        scratch.Master("");
        var inbox = new MemoryInbox([.. Enumerable.Range(0, LeadsHarvest.Cap + 5).Select(i => Alert($"a{i}", $"t{i}", Empty))]);

        await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(false, CancellationToken.None);

        Assert.Equal([LeadsHarvest.Cap], inbox.Maxes);
        Assert.DoesNotContain(0, inbox.Maxes);
    }

    [Fact]
    public async Task On_appends_to_the_day_s_leads_file_and_never_rewrites_it()
    {
        using var scratch = new Scratch();
        scratch.Master("");
        scratch.Write("nightly/leads-2026-10-23.md", "# Leads harvested by the records run\n");
        var inbox = new MemoryInbox(Alert("a1", "t1", Whole));
        await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(true, CancellationToken.None);
        string leads = File.ReadAllText(Path.Combine(scratch.Root, "nightly", "leads-2026-10-23.md"));
        Assert.StartsWith("# Leads harvested by the records run\n", leads, StringComparison.Ordinal);
        Assert.Contains("the 30-minute inbox pass", leads, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shadow_archives_nothing_and_writes_no_leads_file()
    {
        using var scratch = new Scratch();
        scratch.Master("");
        var inbox = new MemoryInbox(Alert("a1", "t1", Whole));
        string line = await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(false, CancellationToken.None);
        Assert.Empty(inbox.Archived);
        Assert.False(File.Exists(Path.Combine(scratch.Root, "nightly", "leads-2026-10-23.md")));
        Assert.False(File.Exists(Path.Combine(scratch.Root, "leads-shadow", "canary.tsv")));
        Assert.Equal("SHADOW alerts 1, requisitions 2, pass 1, blocks unread 0, digest headers skipped 1, already harvested 0", line);
    }

    private const string LaddersJobs =
        "Jobs Posted in the Last 24 Hours Senior Software Engineer, Full-Stack $160K - $210K* | Epic | Remote Apply Now Apply Now " +
        "Web Technical Lead $120K - $145K* | RIVA Solutions Inc. | Remote Apply Now Apply Now *Ladders estimates are based on our calculations.";

    [Fact]
    public async Task A_Ladders_alert_filed_under_Updates_is_harvested_and_left_where_it_is()
    {
        // 36 Ladders alerts in the 30 days to 11/19, every one labelled CATEGORY_UPDATES with no INBOX, none harvested.
        using var scratch = new Scratch();
        scratch.Master("");
        var inbox = new MemoryInbox(Ladders("1a1be0252b513022", "CATEGORY_UPDATES", "UNREAD"));

        string line = await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(true, CancellationToken.None);

        string leads = File.ReadAllText(Path.Combine(scratch.Root, "nightly", "leads-2026-10-23.md"));
        Assert.Contains("## 1a1be0252b513022 | Ladders, jobs@my.theladders.com", leads, StringComparison.Ordinal);
        Assert.Contains("| Epic | Senior Software Engineer, Full-Stack | Remote; board's estimate $160K - $210K, not a posted band", leads, StringComparison.Ordinal);
        Assert.Empty(inbox.Archived);
        Assert.Contains("harvested 1 to nightly/leads-2026-10-23.md, 0 archived and read back, 0 failed, 0 left", line, StringComparison.Ordinal);
        Assert.Contains("1 outside the inbox left where they are", line, StringComparison.Ordinal);
        Assert.All(inbox.Queries.Where(q => q.Contains("theladders", StringComparison.Ordinal)), q => Assert.DoesNotContain("in:inbox", q, StringComparison.Ordinal));
        Assert.Contains("jobs@my.theladders.com\tLadders\t1\t1\tok", File.ReadAllText(Path.Combine(scratch.Root, "leads-shadow", "canary.tsv")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_alert_a_leads_file_already_names_is_not_harvested_twice()
    {
        using var scratch = new Scratch();
        scratch.Master("");
        scratch.Write("nightly/leads-2026-10-22.md", "## 1a1be0252b513022 | Ladders, jobs@my.theladders.com | 2026-10-22 08:00 Central\n");
        var inbox = new MemoryInbox(Ladders("1a1be0252b513022", "CATEGORY_UPDATES"), Ladders("1a1be0252b5130ff", "CATEGORY_UPDATES"));

        string line = await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(true, CancellationToken.None);

        string leads = File.ReadAllText(Path.Combine(scratch.Root, "nightly", "leads-2026-10-23.md"));
        Assert.Contains("## 1a1be0252b5130ff", leads, StringComparison.Ordinal);
        Assert.DoesNotContain("1a1be0252b513022", leads, StringComparison.Ordinal);
        Assert.DoesNotContain("1a1be0252b513022", inbox.Read);
        Assert.StartsWith("ON alerts 1,", line, StringComparison.Ordinal);
        Assert.Contains("already harvested 1", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sender_with_mail_and_nothing_harvested_is_named_by_the_canary()
    {
        // An alert that never reads whole is never harvested: an empty harvest that is not a quiet board says so.
        using var scratch = new Scratch();
        scratch.Master("");
        var inbox = new MemoryInbox(new InboxMessage("1a1be0252b5130aa", "t9", "Ladders <jobs@inform.theladders.com>", "Your weekly digest", Morning, "a layout no reader knows") { Labels = ["CATEGORY_UPDATES"] });

        string line = await new LeadsHarvest(scratch.Store, inbox, new FixedTime(Morning)).RunAsync(true, CancellationToken.None);

        string canary = File.ReadAllText(Path.Combine(scratch.Root, "leads-shadow", "canary.tsv"));
        Assert.Contains("jobs@inform.theladders.com\tLadders\t1\t0\tEMPTY", canary, StringComparison.Ordinal);
        Assert.Contains("jobs@my.theladders.com\tLadders\t0\t0\tok", canary, StringComparison.Ordinal);
        Assert.EndsWith("| canary: mail and 0 harvested in 7 days from jobs@inform.theladders.com", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Triage_hands_the_model_only_mail_no_triage_run_has_judged()
    {
        using var scratch = new Scratch();
        scratch.Write(InboxTriage.Seen, "# Gmail id\tdecision\twhy\nm1\tleave\ta person\nm2\tarchive\tan alert\n");
        var inbox = new MemoryInbox(
            new InboxMessage("m1", "t1", "x@y.example", "s", Morning, ""),
            new InboxMessage("m2", "t2", "x@y.example", "s", Morning, ""),
            new InboxMessage("m3", "t3", "x@y.example", "s", Morning, ""));
        Assert.Equal(["m3"], await new InboxTriage(scratch.Store, inbox).UnjudgedAsync(CancellationToken.None));
        Assert.Equal("in:inbox", inbox.Queries.Single());
    }

    [Fact]
    public async Task Triage_with_no_seen_file_yet_hands_over_everything_in_the_window()
    {
        using var scratch = new Scratch();
        var inbox = new MemoryInbox(new InboxMessage("m1", "t1", "x@y.example", "s", Morning, ""));
        Assert.Equal(["m1"], await new InboxTriage(scratch.Store, inbox).UnjudgedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Triage_reads_whatever_is_still_in_the_inbox_however_old()
    {
        // The 10/19 Ladders alert sat in the inbox past the old two-day window, so no run ever judged it
        // (PROMPT-JOBHUNT-OFF-THE-LAPTOP section 1). The search names the inbox and no age.
        using var scratch = new Scratch();
        var old = new InboxMessage("o1", "t1", "jobs@my.theladders.com", "jobs for you", Morning.AddDays(-4), "");
        var inbox = new MemoryInbox(old);
        Assert.Equal(["o1"], await new InboxTriage(scratch.Store, inbox).UnjudgedAsync(CancellationToken.None));
        Assert.DoesNotContain("newer_than", inbox.Queries.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_Google_token_is_named_and_says_how_to_restore_it()
    {
        // The 09:20 and 09:50 passes of 2026-10-23 each wrote three identical "400 (Bad Request)" lines after
        // Steve's password change revoked the token; the pass now names the cause once.
        var credentials = new GoogleCredentials("id", "secret", "revoked");
        var refused = await Assert.ThrowsAsync<GoogleTokenRefusedException>(() => credentials.ClientAsync(new Answering(System.Net.HttpStatusCode.BadRequest), CancellationToken.None));
        Assert.Equal(400, refused.Status);
        string line = AtsSweepTimer.Describe(refused);
        Assert.StartsWith("BLOCKED: Google refused the refresh token (HTTP 400)", line, StringComparison.Ordinal);
        Assert.Contains("get_google_token_j.py", line, StringComparison.Ordinal);
        Assert.StartsWith("FAILED: InvalidOperationException: x", AtsSweepTimer.Describe(new InvalidOperationException("x")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_triage_run_is_fired_only_when_TRIAGE_is_on()
    {
        Assert.Equal("TRIAGE", Dispatch.Gate(InboxTriage.Event));
        Assert.Equal("BOOKKEEPING_DISPATCH", Dispatch.Gate(CentralClock.Bookkeeping));
        Assert.Equal("NIGHTLY_DISPATCH", Dispatch.Gate(CentralClock.Reply));
    }

    [Fact]
    public void The_pass_runs_every_thirty_minutes()
    {
        var run = typeof(AtsSweepTimer).GetMethod(nameof(AtsSweepTimer.RunAsync))!;
        Assert.Equal("AtsSweep", run.GetCustomAttribute<FunctionAttribute>()!.Name);
        var timer = run.GetParameters()[0].GetCustomAttribute<TimerTriggerAttribute>()!;
        Assert.Equal("0 20,50 * * * *", timer.Schedule);
    }

    [Fact]
    public void No_code_under_leads_or_the_triage_step_can_send_draft_trash_or_delete()
    {
        string root = Root();
        string code = SliceCode(root, "Leads")
            + SliceCode(root, "Triage")
            + File.ReadAllText(Path.Combine(root, "functions", "jobhunt", "AtsSweepTimer.cs"));
        foreach (string forbidden in new[] { "/send", "/drafts", "/trash", "batchDelete", "batchModify", "DeleteAsync", "HttpMethod.Delete", "addLabelIds" })
        {
            Assert.DoesNotContain(forbidden, code, StringComparison.Ordinal);
        }
    }

    private static InboxMessage Alert(string id, string thread, string text) =>
        new(id, thread, "LinkedIn Job Alerts <jobalerts-noreply@linkedin.com>", "Lead Engineer at Acme", Morning, text.Replace('\n', ' ')) { Lines = text, Labels = ["INBOX"] };

    private static InboxMessage Ladders(string id, params string[] labels) =>
        new(id, "t-" + id, "Ladders <jobs@my.theladders.com>", "Work Remotely - New Openings", Morning, LaddersJobs) { Labels = labels };

    /// <summary>Every .cs file of one slice, read across the Function's three rings (ADR-117).</summary>
    private static string SliceCode(string root, string slice) => string.Join("\n", new[] { "JobHunt.Domain", "JobHunt.Application", "JobHunt.Infrastructure" }
        .Select(ring => Path.Combine(root, "functions", ring, "Features", slice))
        .Where(Directory.Exists)
        .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
        .Select(File.ReadAllText));

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "infra", "jobhunt.bicep")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("infra/jobhunt.bicep not found above " + AppContext.BaseDirectory);
    }

    /// <summary>An inbox in memory: the searches it was asked, its archives recorded.</summary>
    private sealed class MemoryInbox(params InboxMessage[] messages) : IInbox
    {
        public List<string> Archived { get; } = [];

        public List<string> Queries { get; } = [];

        public List<int> Maxes { get; } = [];

        public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct)
        {
            // The fake reads the string the Gmail adapter would send, so the searches are held as they go out.
            string query = GmailQuery.Compose(search);
            Queries.Add(query);
            Maxes.Add(max);
            // A board's search names one sender or one domain; the ATS search's list in brackets and the triage
            // search's bare "in:inbox" take the whole inbox, as before.
            var from = System.Text.RegularExpressions.Regex.Match(query, @"from:([^\s(]+)");
            var found = from.Success
                ? messages.Where(m => m.Address == from.Groups[1].Value || Mail.Domain(m.Address) == from.Groups[1].Value)
                : messages;
            return Task.FromResult<IReadOnlyList<string>>([.. found.Select(m => m.Id).Take(max)]);
        }

        public List<string> Read { get; } = [];

        public Task<InboxMessage> ReadAsync(string id, CancellationToken ct)
        {
            Read.Add(id);
            return Task.FromResult(messages.Single(m => m.Id == id));
        }

        public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. messages.Where(m => m.ThreadId == threadId).Select(m => m.From)]);

        public Task<bool> ArchiveAsync(string id, CancellationToken ct)
        {
            Archived.Add(id);
            return Task.FromResult(true);
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>A client factory whose every call is answered with one status, and no network.</summary>
    private sealed class Answering(System.Net.HttpStatusCode status) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(status));

        private sealed class Handler(System.Net.HttpStatusCode status) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{\"error\":\"invalid_grant\"}") });
        }
    }
}
