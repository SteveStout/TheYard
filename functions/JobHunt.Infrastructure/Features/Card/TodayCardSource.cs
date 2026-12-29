using System.Text.RegularExpressions;

namespace JobHunt.Infrastructure.Features.Card;

/// <summary>
/// Reads what the morning card is drawn from: the newest real reply run's queue of the day, the week's LinkedIn
/// follow-ups from the network log after it, and every draft they or the
/// carried rejection reads name, and the drafts held items keep (with the DO-NOT-SEND note and the .gate.md beside each), the dispatcher's STATUS.md,
/// LEFT-FOR-STEVE.md, ANSWERED.md, WALLS.md and DECISION.md, the day's APPLY-ESSAYS file, TODAY.md as it stands, and
/// the next 72 hours of the calendar with each call's must-answers line from its company's NOTES file, and the week's
/// funnel line from nightly/funnel.log through yesterday with the senior third's line under it (SeniorShare), the SENT YESTERDAY counts from dispatch/DARK-COUNTS.md, the DARK lines of dispatch/NOT-WORKING.md, the health lines' sources (TodayHealthSource), dispatch/INTERVIEW-DAYS.txt, and the CARD-MORE.md the last card named, read as part of it. A file that is
/// not there reads as empty; the card says so where it matters.
/// </summary>
public sealed partial class TodayCardSource(IShareReader store, IHttpClientFactory http, TimeProvider time)
{
    /// <summary>The dispatcher's folder on the share.</summary>
    public const string Dispatch = "dispatch";

    /// <summary>Every input the card draws.</summary>
    /// <param name="ct">Cancels the reads.</param>
    public async Task<TodayInputs> ReadAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var local = CentralClock.Local(now);
        string day = $"nightly/{local:yyyy-MM-dd}";
        var runs = new List<(string, bool)>();
        foreach (string folder in await store.ListFoldersAsync(day, ct))
        {
            if (ReplyRetry.IsRun(folder))
            {
                runs.Add((folder, await store.ExistsAsync($"{day}/{folder}/{ReplyRetry.Queue}", ct)));
            }
        }
        string? run = TodayParts.NewestRun(runs);
        string? queuePath = run is null ? null : $"{day}/{run}/{ReplyRetry.Queue}";
        string queue = queuePath is null ? string.Empty : await TextAsync(queuePath, ct);
        string followUps = await TextAsync(FollowUpQueue.Path(FollowUpQueue.Monday(DateOnly.FromDateTime(local))), ct);
        if (followUps.Length > 0)
        {
            queue = queue.Length > 0 ? queue + "\n" + followUps : followUps;
        }
        string previous = await TextAsync(TodayCard.Path, ct);
        // What the last card moved to its CARD-MORE.md (its rejection reads among it) is carried as if it stood in the card.
        if (TodayCard.MoreOf(previous) is { } more)
        {
            previous += "\n\n" + await TextAsync(more, ct);
        }
        var drafts = new Dictionary<string, string>(StringComparer.Ordinal);
        var doNotSend = new HashSet<string>(StringComparer.Ordinal);
        var gates = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in TodayCard.DraftPaths(queue, previous))
        {
            string stem = path.Contains('.', StringComparison.Ordinal) ? path[..path.LastIndexOf('.')] : path;
            if (await store.ExistsAsync(stem + ".DO-NOT-SEND.txt", ct))
            {
                doNotSend.Add(path);
            }
            if (await store.ExistsAsync(path, ct))
            {
                drafts[path] = await TextAsync(path, ct);
            }
            // The whole gate file: TodayReplies.Gate reads its verdict, fit and must-answers lines, not the first line alone.
            string gate = await TextAsync(stem + ".gate.md", ct);
            if (gate.Length > 0)
            {
                gates[path] = gate;
            }
        }
        string essaysPath = $"{day}/APPLY-ESSAYS-{local:yyyy-MM-dd}.md";
        bool essays = await store.ExistsAsync(essaysPath, ct);
        var tracker = TrackerCsvText.Parse(await TextAsync(MergePaths.Master, ct));
        var calls = await CallsAsync(now, tracker, ct);
        string funnel = await new FunnelSource(store).LogAsync(ct);
        var yesterday = DateOnly.FromDateTime(local).AddDays(-1);
        string? counts = await store.ExistsAsync(DarkCounts.Path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(DarkCounts.Path, ct)) : null;
        return new TodayInputs(
            local,
            queuePath,
            queue,
            drafts,
            doNotSend,
            gates,
            await TextAsync($"{Dispatch}/STATUS.md", ct),
            await TextAsync($"{Dispatch}/LEFT-FOR-STEVE.md", ct),
            await TextAsync($"{Dispatch}/ANSWERED.md", ct),
            await TextAsync($"{Dispatch}/WALLS.md", ct),
            await TextAsync($"{Dispatch}/DECISION.md", ct),
            essays ? essaysPath : null,
            essays ? await TextAsync(essaysPath, ct) : string.Empty,
            previous,
            calls,
            FunnelWeek.Text(funnel, yesterday) + "\n\n" + SeniorShare.Line(tracker, yesterday))
        {
            SentYesterday = DarkCounts.Head(counts, now, FunnelWeek.Booked(funnel, yesterday)),
            Signal = (await TextAsync(TodayCard.SignalPath, ct)).Split('\n')[0].Trim(),
            Reconnects = await TextAsync(TodayCard.ReconnectsPath(DateOnly.FromDateTime(local)), ct),
            Unblock = await UnblockAsync(DateOnly.FromDateTime(local), tracker, ct),
            UnblockList = await TextAsync(TodayUnblock.ListPath, ct),
            FollowUps = await TextAsync(WeekFiles.ListPath(DateOnly.FromDateTime(local)), ct),
            ColdFollowUps = await TextAsync(ColdCard.LedgerPath(yesterday), ct),
            Tracker = tracker,
            LinkedInThreads = await ThreadsAsync(ct),
            Bookings = Bookings(await CalendarWeek.ReadRangeAsync(http, now.AddDays(-2), now.AddDays(30), false, ct)),
            Listed = await TextAsync(TodayDrafts.Path, ct),
            Dark = TodayCard.DarkLines(await TextAsync(TodayCard.NotWorkingPath, ct)),
            CallChanges = TodayCallChanges.Recent(await TextAsync(TodayCallChanges.Path, ct), now),
            NotWorking = [.. TodayParts.Lines(await TextAsync(TodayCard.NotWorkingPath, ct)).Where(l => l.StartsWith("NOT WORKING: ", StringComparison.Ordinal)),
                .. TodayCard.ReconnectNotWorking(await TextAsync(TodayCard.ReconnectNotWorkingPath, ct), DateOnly.FromDateTime(local))],
            Waiting = TodayCard.WaitingLine(await TextAsync(TodayCard.WaitingPath, ct)),
            LinkedIn = await LinkedInAsync(ct),
            Screened = await TextAsync(TodayScreened.Path(yesterday), ct) + await TextAsync(TodayScreened.Path(DateOnly.FromDateTime(local)), ct),
            Declines = await TextAsync(TodayDeclines.Path(yesterday), ct) + await TextAsync(TodayDeclines.Path(DateOnly.FromDateTime(local)), ct),
            Health = await new TodayHealthSource(store).ReadAsync(local, ct),
            InterviewDays = await store.ExistsAsync(TodayInterview.Path, ct) ? NoEmailDays.Parse(await TextAsync(TodayInterview.Path, ct)) : NoEmailDays.None,
        };
    }

    /// <summary>Every LinkedIn conversation read the 6 AM program left, in its folder and the network log's done folder.</summary>
    /// <param name="ct">Cancels the reads.</param>
    private async Task<IReadOnlyList<string>> ThreadsAsync(CancellationToken ct)
    {
        var texts = new List<string>();
        foreach (string folder in FunnelSource.LinkedInFolders)
        {
            foreach (var file in (await store.ListFilesAsync(folder, ct)).Where(f => f.Name.EndsWith(".tsv", StringComparison.Ordinal)))
            {
                texts.Add(await TextAsync($"{folder}/{file.Name}", ct));
            }
        }
        return texts;
    }

    /// <summary>The calls the calendar answered as the card's bookings, or none when it was not read.</summary>
    /// <param name="calls">CalendarWeek.ReadRangeAsync's answer, null when the calendar was not read.</param>
    public static IReadOnlyList<TodayBooking> Bookings(IReadOnlyList<CalendarCall>? calls) =>
        [.. (calls ?? []).Select(c => new TodayBooking(c.Updated, c.At, c.Attendees))];

    /// <summary>
    /// The must-answers line for a call: the first "UNANSWERED IN WRITING" or "NOT IN WRITING" line of the NOTES file
    /// whose company the call's line names, or which file holds none, or that no NOTES file names the company.
    /// </summary>
    /// <param name="call">The call's card line.</param>
    /// <param name="notes">Each NOTES file's name with its text.</param>
    public static string MustAnswers(string call, IReadOnlyList<(string Name, string Text)> notes) => MustAnswers(call, notes, [], []);

    /// <summary>
    /// The must-answers line, the company named by the call's line, by the work domain of anyone on the event
    /// (onboardmeetings.com names OnBoard), or by the company a tracker row gives an attendee's address: a recruiter's
    /// invite is titled with two names and no company.
    /// </summary>
    /// <param name="call">The call's card line.</param>
    /// <param name="notes">Each NOTES file's name with its text.</param>
    /// <param name="attendees">The addresses on the event other than Steve's.</param>
    /// <param name="tracker">The tracker's rows.</param>
    public static string MustAnswers(string call, IReadOnlyList<(string Name, string Text)> notes, IReadOnlyList<string> attendees, IReadOnlyList<string[]> tracker)
    {
        var names = new List<string> { call };
        foreach (string address in attendees)
        {
            if (CompanyKey.Of(address) is { Length: > 0 } key && !PersonalDomains.All.Contains(key))
            {
                names.Add(key.Split('.')[0]);
            }
            names.AddRange(tracker.Where(r => r.Length >= 6 && r[5].Contains(address, StringComparison.OrdinalIgnoreCase)).Select(r => r[2]));
        }
        var letters = names.Select(n => Letters().Replace(n.ToUpperInvariant(), string.Empty)).ToList();
        foreach (var (name, text) in notes)
        {
            string key = name["NOTES-".Length..^".md".Length].Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
            if (key.Length < 3 || !letters.Any(l => l.Contains(key, StringComparison.Ordinal)))
            {
                continue;
            }
            string? open = TodayParts.Lines(text).Select(l => l.Trim()).FirstOrDefault(l => l.Contains("NOT IN WRITING", StringComparison.Ordinal) || l.Contains("UNANSWERED IN WRITING", StringComparison.Ordinal));
            return open is null
                ? $"Must-answers: {name} holds no UNANSWERED IN WRITING card; read it before the call."
                : $"Must-answers: {(open.Length > 300 ? open[..300] + "..." : open)} ({name})";
        }
        return "Must-answers: no NOTES file names this company, so none is on record in writing.";
    }

    private async Task<IReadOnlyList<string>> CallsAsync(DateTimeOffset now, IReadOnlyList<string[]> tracker, CancellationToken ct)
    {
        var calls = await CalendarWeek.ReadCallsAsync(http, now, 3, "No interview or call on the calendar in the next 72 hours (Google Calendar, primary).", ct);
        if (!calls.Any(c => c.Line.EndsWith("(Google Calendar)", StringComparison.Ordinal)))
        {
            return [.. calls.Select(c => c.Line)];
        }
        var notes = new List<(string, string)>();
        foreach (var file in await store.ListFilesAsync(string.Empty, ct))
        {
            if (file.Name.StartsWith("NOTES-", StringComparison.Ordinal) && file.Name.EndsWith(".md", StringComparison.Ordinal))
            {
                notes.Add((file.Name, await TextAsync(file.Name, ct)));
            }
        }
        return [.. calls.Select(c => c.Line.EndsWith("(Google Calendar)", StringComparison.Ordinal) ? $"{c.Line}. {MustAnswers(c.Line, notes, c.Attendees, tracker)}" : c.Line)];
    }

    /// <summary>The site's public read of LinkedIn posting, the address the card's line links to.</summary>
    public const string LinkedInStatus = "https://theyard.stevenstout.biz/api/linkedin/status";

    /// <summary>
    /// LinkedIn posting's status from the site's public read, twenty seconds at most, with no credential; null when it
    /// did not answer or the answer could not be read, which draws no line rather than a wrong one.
    /// </summary>
    private async Task<LinkedInPosting?> LinkedInAsync(CancellationToken ct)
    {
        try
        {
            using var client = http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            using var request = new HttpRequestMessage(HttpMethod.Get, LinkedInStatus);
            request.Headers.UserAgent.Add(new System.Net.Http.Headers.ProductInfoHeaderValue("theyard-card", "1"));
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }
            using var json = await System.Text.Json.JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = json.RootElement;
            return new LinkedInPosting(root.GetProperty("state").GetString()!,
                root.TryGetProperty("expires_at", out var expires) ? expires.GetString() : null, root.GetProperty("reconnect_url").GetString()!);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException or KeyNotFoundException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>The newest jobs file of the last two days against the tracker, for the card's first lines.</summary>
    private async Task<IReadOnlyList<UnblockRow>> UnblockAsync(DateOnly day, IReadOnlyList<string[]> tracker, CancellationToken ct)
    {
        foreach (DateOnly date in new[] { day, day.AddDays(-1) })
        {
            string jobs = await TextAsync($"JOBS-{date:yyyy-MM-dd}.md", ct);
            if (jobs.Length > 0)
            {
                return TodayUnblock.Rows(jobs, tracker);
            }
        }
        return [];
    }

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await store.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(path, ct)) : string.Empty;

    [GeneratedRegex("[^A-Z]")]
    private static partial Regex Letters();
}
