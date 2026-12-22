using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.NetworkLog;

/// <summary>One row of a dry run: whose, the verdict and every reason, and the HTML a send would carry.</summary>
/// <param name="Day">The would-sends day the row came from.</param>
/// <param name="Person">The name the index carries.</param>
/// <param name="Company">The row's company.</param>
/// <param name="Address">The address.</param>
/// <param name="Reasons">Every reason that holds it; empty when it would send.</param>
/// <param name="ThreadId">The thread a send would go into.</param>
/// <param name="Html">The HTML a send would carry, null when held.</param>
/// <param name="Text">The plain part a send would carry, null when held.</param>
public sealed record DryRunRow(DateOnly Day, string Person, string Company, string Address, IReadOnlyList<string> Reasons, string ThreadId, string? Html, string? Text = null)
{
    /// <summary>True when nothing holds it.</summary>
    public bool WouldSend => Reasons.Count == 0;
}

/// <summary>What a dry run wrote and found.</summary>
/// <param name="Path">The report's path on the share.</param>
/// <param name="Rows">Each row judged, in the order judged.</param>
public sealed record DryRunResult(string Path, IReadOnlyList<DryRunRow> Rows);

/// <summary>
/// The reconnects of past days replayed through the real guards, the topic's checks, the render and its checks, as a
/// pass with sending on would judge them: each row a day's would-sends index names, by its address. As of the morning,
/// a row is judged as that day's 06:00 Central pass would have judged it, later messages and its own draft set aside;
/// as of now, as it stands, a same-company row's last message from Steve read from its threads now, since stored rows
/// are refreshed only by the morning's ingest. It is handed no mail port and no draft port, writes no row, and mints
/// its codes in memory only: the report and the HTML beside it are all it writes.
/// </summary>
/// <param name="rows">The conversation rows, read only.</param>
/// <param name="gmail">The thread reader.</param>
/// <param name="share">The share.</param>
public sealed class ReconnectDryRun(IConversationReader rows, IThreadReader gmail, IMergeStore share)
{
    /// <summary>The hour, Central, the morning pass judges at.</summary>
    public const int MorningHour = 6;

    /// <summary>Judges every row of the days' indexes and writes the report; answers where and what.</summary>
    /// <param name="days">Central days that have a would-sends index.</param>
    /// <param name="morning">True for as of each day's 06:00 pass, false for as of now.</param>
    /// <param name="now">The clock.</param>
    /// <param name="ct">The cancellation.</param>
    public async Task<DryRunResult> RunAsync(IReadOnlyList<DateOnly> days, bool morning, DateTimeOffset now, CancellationToken ct)
    {
        var inputs = await new ReconnectFiles(share).InputsAsync(ct);
        var open = await rows.OpenAsync(ct);
        var judged = new List<DryRunRow>();
        foreach (var day in days)
        {
            DateTimeOffset? asOf = morning ? Morning(day) : null;
            var at = asOf ?? now;
            var passDay = DateOnly.FromDateTime(CentralClock.Local(at));
            var entries = await IndexAsync(day, ct);
            var found = new List<(Conversation Row, string Name)>();
            foreach (var (name, address) in entries)
            {
                if (await rows.FindAsync(address.ToLowerInvariant(), ct) is { } row)
                {
                    found.Add((morning ? row with { State = ConversationState.Open, DraftId = null, DraftedAt = null } : row, name));
                }
                else
                {
                    judged.Add(new DryRunRow(day, name, "", address, ["no row"], "", null));
                }
            }
            var all = morning ? open : await AsReadNowAsync(open, found.Select(f => Reconnects.Company(f.Row)).ToHashSet(StringComparer.Ordinal), ct);
            var goneTo = new List<string>();
            var sentTo = all.Where(r => r.DraftId?.StartsWith(Reconnects.SentPrefix, StringComparison.Ordinal) == true && r.DraftedAt is { } sent && sent <= at && at - sent < TimeSpan.FromDays(ReconnectGuards.CompanyDays))
                .Select(Reconnects.Company).ToList();
            foreach (var (row, name) in found.OrderByDescending(f => f.Row.LastExchangeAt).ThenBy(f => f.Row.PersonKey, StringComparer.Ordinal))
            {
                judged.Add(await JudgeAsync(day, passDay, row, name, all.Where(r => r.PersonKey != row.PersonKey).ToList(), goneTo, sentTo, inputs, asOf, at, ct));
            }
        }
        return new DryRunResult(await WriteAsync(judged, morning, now, ct), judged);
    }

    /// <summary>The UTC instant of 06:00 Central on the day, under daylight time or standard time alike.</summary>
    public static DateTimeOffset Morning(DateOnly day)
    {
        var guess = new DateTimeOffset(day.ToDateTime(new TimeOnly(MorningHour + 6, 0)), TimeSpan.Zero);
        return guess - (CentralClock.Local(guess) - day.ToDateTime(new TimeOnly(MorningHour, 0)));
    }

    private async Task<DryRunRow> JudgeAsync(DateOnly day, DateOnly passDay, Conversation row, string name, IReadOnlyList<Conversation> others, List<string> goneTo, List<string> sentTo, ReconnectInputs inputs, DateTimeOffset? asOf, DateTimeOffset at, CancellationToken ct)
    {
        var threads = await ReconnectJudge.ReadAsync(gmail, row, asOf, ct);
        string company = Reconnects.Company(row);
        var context = new ReconnectContext(threads.All, inputs.Blacklist, sentTo.Count(c => c.Length > 0 && c == company), goneTo.Count, at)
        {
            Subjects = threads.Subjects,
            CompanyToday = ReconnectJudge.CompanyToday(row, passDay, others, goneTo, asOf),
            Unread = threads.Unread,
            Tracker = inputs.Tracker,
            Holds = inputs.Holds,
        };
        var reasons = ReconnectGuards.All(row, context).ToList();
        if (TopicLineRule.Fails(row.TopicLine ?? "", row.LastSubject ?? threads.First.Subject) is { } topic)
        {
            reasons.Add($"topic: {topic}");
        }
        FollowUpDraft? mail = null;
        if (reasons.Count == 0)
        {
            string code = RefCodes.New(inputs.Taken);
            mail = ReconnectTemplate.Render(row.FirstName, row.TopicLine ?? "", row.LastSubject ?? threads.First.Subject, ReconnectTemplate.QuestionFor(row.Company ?? row.CompanyKey, inputs.Tracker, passDay), code);
            reasons.AddRange(ReconnectTemplate.Check(mail, code));
        }
        if (reasons.Count == 0)
        {
            goneTo.Add(company);
            sentTo.Add(company);
        }
        bool goes = reasons.Count == 0;
        return new DryRunRow(day, name, row.Company ?? row.CompanyKey ?? "", row.Email ?? "", reasons, row.ThreadIds.Count > 0 ? row.ThreadIds[0] : "",
            goes ? NetworkFiles.WouldSendText(row, mail!) : null, goes ? mail!.Text : null);
    }

    /// <summary>The open rows with each same-company row's last message from Steve read from its threads now.</summary>
    private async Task<IReadOnlyList<Conversation>> AsReadNowAsync(IReadOnlyList<Conversation> open, IReadOnlySet<string> companies, CancellationToken ct)
    {
        var read = new List<Conversation>();
        foreach (var row in open)
        {
            if (!companies.Contains(Reconnects.Company(row)) || Reconnects.Company(row).Length == 0)
            {
                read.Add(row);
                continue;
            }
            var threads = await ReconnectJudge.ReadAsync(gmail, row, null, ct);
            var mine = threads.All.Messages.Where(m => m.Outbound || HumanSenderRule.IsSteve(m.From)).Select(m => (DateTimeOffset?)m.At).Max();
            read.Add(mine is { } last && (row.LastOutboundAt is not { } stored || last > stored) ? row with { LastOutboundAt = last } : row);
        }
        return read;
    }

    /// <summary>The names and addresses a day's would-sends index holds, in its order.</summary>
    private async Task<IReadOnlyList<(string Name, string Address)>> IndexAsync(DateOnly day, CancellationToken ct)
    {
        string path = NetworkFiles.WouldSendsIndex(day);
        if (!await share.ExistsAsync(path, ct))
        {
            return [];
        }
        return [.. TrackerCsvText.Decode(await share.ReadAsync(path, ct)).Split('\n').Select(l => l.TrimEnd('\r').Split('\t'))
            .Where(f => f.Length >= 3 && f[2].Contains('@', StringComparison.Ordinal)).Select(f => (f[1].Trim(), f[2].Trim()))];
    }

    /// <summary>The report, a line a row, and each would-send's HTML and text in a folder beside it.</summary>
    private async Task<string> WriteAsync(IReadOnlyList<DryRunRow> judged, bool morning, DateTimeOffset now, CancellationToken ct)
    {
        string stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "Z-" + (morning ? "morning" : "now");
        string folder = $"{NetworkFiles.DryRuns}/{stamp}";
        await share.EnsureFolderAsync(NetworkFiles.Folder, ct);
        await share.EnsureFolderAsync(NetworkFiles.DryRuns, ct);
        await share.EnsureFolderAsync(folder, ct);
        var text = new StringBuilder("Day\tPerson\tCompany\tAddress\tVerdict\tReasons\tThread\n");
        foreach (var row in judged)
        {
            text.Append(CultureInfo.InvariantCulture, $"{row.Day:yyyy-MM-dd}\t{Clean(row.Person)}\t{Clean(row.Company)}\t{row.Address}\t{(row.WouldSend ? "would send" : "held")}\t{Clean(string.Join(", ", row.Reasons))}\t{row.ThreadId}\n");
            if (row is { Html: { } html, Text: { } plain })
            {
                await share.WriteAsync($"{folder}/{NetworkFiles.Safe(row.ThreadId)}.html", TrackerCsvText.Encode(html), ct);
                await share.WriteAsync($"{folder}/{NetworkFiles.Safe(row.ThreadId)}.txt", TrackerCsvText.Encode(plain), ct);
            }
        }
        string path = $"{NetworkFiles.DryRuns}/{stamp}.tsv";
        await share.WriteAsync(path, TrackerCsvText.Encode(text.ToString()), ct);
        return path;
    }

    private static string Clean(string field) => field.Replace('\t', ' ').Replace('\n', ' ').Trim();
}
