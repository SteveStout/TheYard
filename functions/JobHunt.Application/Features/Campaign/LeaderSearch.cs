using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using JobHunt.Application.Shared.Mail;
using JobHunt.Application.Shared.Walls;
using JobHunt.Domain.Shared.Mail;

namespace JobHunt.Application.Features.Campaign;

/// <summary>What the domain search is asked: a company's registrable domain, or its name when no domain is known.</summary>
public sealed record LeaderQuery(string? Domain, string? Company);

/// <summary>A leader the finder named, with the address it verified, the first public page it cites and the domain it answered for.</summary>
public sealed record FoundLeader(string FirstName, string LastName, string Position, string Email, string SourceUrl, string Domain);

/// <summary>The finder's answer: the leader kept, or none, and the searches it was charged (Hunter charges a search only with a result).</summary>
public sealed record LeaderAnswer(FoundLeader? Leader, int Charged);

/// <summary>A finder that names a company's engineering leader (Hunter's domain search).</summary>
public interface ILeaderSearch
{
    /// <summary>The finder's name, which names its month's count file (AddressSearch.CountPath).</summary>
    string Name { get; }

    /// <summary>The first leader by LeaderSearch.Rank with a verified address, or none.</summary>
    Task<LeaderAnswer> LeadersAsync(LeaderQuery query, CancellationToken ct);
}

/// <summary>Where a domain search's company comes from, in the order they are asked.</summary>
public enum LeaderKind
{
    /// <summary>An application of the week with no named person: a Track A row (A v5).</summary>
    Applied,

    /// <summary>A company with a .NET posting in the board scan's last 14 days and no lead in 30: a posted row (P v4).</summary>
    Posted,

    /// <summary>A company in the book with no person's address and no send in 30 days: a cold row (B v2).</summary>
    Cold,
}

/// <summary>One company the domain search may ask about.</summary>
public sealed record LeaderTarget(LeaderKind Kind, string Company, string? Domain, string? RoleTitle, string? PostingUrl, DateTimeOffset? AppliedAt);

/// <summary>
/// The companies the domain search may ask about, a posting's link once a company's domain is known, and the lead writes the
/// feeds use (ITrackABook), so a found leader is written as any other row.
/// </summary>
public interface ILeaderBook : ITrackABook
{
    /// <summary>The targets in order: the week's applications with no named person, then fresh .NET postings, then the book's companies with no person.</summary>
    Task<IReadOnlyList<LeaderTarget>> TargetsAsync(DateTimeOffset now, CancellationToken ct);

    /// <summary>The newest posting at the domain with the title, or null.</summary>
    Task<string?> PostingUrlAsync(string domain, string roleTitle, CancellationToken ct);
}

/// <summary>The stored text of postings, by their links, for the fit line's phrases (FitLine).</summary>
public interface IPostingTexts
{
    /// <summary>The newest stored description of each posting whose link is given; a link with none is left out.</summary>
    Task<IReadOnlyDictionary<string, string>> TextsAsync(IReadOnlyCollection<string> urls, CancellationToken ct);
}

/// <summary>
/// Filling the day's cap (ADR-118, the addendum on the fit line: the campaign sends to cold contacts when it has too few,
/// through Hunter). After the send, the room left under today's cap asks
/// the finder to name a leader, up to four searches for each place in the room and none once the leaders found fill it
/// (the addendum on filling the room): the week's applications with no named
/// person first (a Track A row, A v5), then companies with a fresh .NET posting and no lead (a posted row, P v4, email first),
/// then the book's companies with no person's address and no send in 30 days (a cold row, B v2, which waits for the lead run to
/// write its WhatTheyDo), then the research list's companies of remote .NET hiring the book does not name (a cold row too). A leader is kept only when the answer holds to the public-page rules (AddressSearch.Refuse) and the
/// domain takes mail. A search counts against the email finder's month cap, in its file, only when the finder was charged; a
/// domain is asked once a month; a refusal stops the pass at the finder's wall. Each leader becomes a lead row through the
/// writer the feeds use, with a code minted the make_ref.py way. It never sends.
/// </summary>
public sealed partial class LeaderSearch(ILeaderBook book, ILeaderSearch finder, IMxCheck mx, IMergeStore store, TimeProvider time)
{
    /// <summary>The month's cap of searches, the email finder's (HUNTER_MONTHLY_CAP); the free plan's 50 when not given.</summary>
    public int MonthCap { get; init; } = 50;

    /// <summary>The lane a found leader's row names, so the send gives it the leader's version (A v5, P v4).</summary>
    public const string Lane = "leaders-hunter";

    /// <summary>The run a cold row is written under.</summary>
    public const string ColdRun = "hunter";

    /// <summary>The hold for a row with no WhatTheyDo clause yet, counted until the lead run writes one.</summary>
    public const string NoWhatTheyDo = "no WhatTheyDo: waits on the lead run";

    /// <summary>The domains and companies asked this month, one a line, so none is paid for twice.</summary>
    public static string SearchedPath(string finderName, DateTimeOffset local) =>
        $"campaign/finder/{finderName}-{local.ToString("yyyy-MM", CultureInfo.InvariantCulture)}-searched.txt";

    /// <summary>
    /// A title's place in the leaders lane's order (RULE 73, one level above the seat): 0 VP or Head of Engineering, 1 CTO,
    /// 2 Director of Engineering, 3 Senior Engineering Manager, 4 Engineering Manager; -1 for any other, an HR or talent title too.
    /// </summary>
    public static int Rank(string? position)
    {
        if (string.IsNullOrWhiteSpace(position) || PostedFeed.IsTalent(position))
        {
            return -1;
        }
        Regex[] order = [VpOrHead(), Cto(), Director(), SeniorManager(), Manager()];
        return Array.FindIndex(order, pattern => pattern.IsMatch(position));
    }

    /// <summary>The searches one pass may ask for each place in the room: Hunter names a kept leader for about one ask in four.</summary>
    public const int AsksPerPlace = 4;

    /// <summary>Asks until the leaders found fill the room, at most four searches a place, and answers the part's line, counts only.</summary>
    public async Task<string> RunAsync(int room, CancellationToken ct)
    {
        if (room <= 0)
        {
            return "domain search: no room";
        }
        int most = room * AsksPerPlace;
        var now = time.GetUtcNow();
        var local = CentralClock.Local(now);
        string countPath = AddressSearch.CountPath(finder.Name, local), searchedPath = SearchedPath(finder.Name, local);
        int used = await store.ExistsAsync(countPath, ct) && int.TryParse(Encoding.UTF8.GetString(await store.ReadAsync(countPath, ct)).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
        var searched = await store.ExistsAsync(searchedPath, ct)
            ? Encoding.UTF8.GetString(await store.ReadAsync(searchedPath, ct)).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var asked = new List<string>();
        var found = new Dictionary<LeaderKind, int> { [LeaderKind.Applied] = 0, [LeaderKind.Posted] = 0, [LeaderKind.Cold] = 0 };
        int dropped = 0, research = 0;
        string? stopped = null;
        HashSet<string>? taken = null;
        try
        {
            foreach (var target in await TargetsAsync(now, local, ct))
            {
                if (asked.Count >= most || used >= MonthCap || found.Values.Sum() >= room)
                {
                    break;
                }
                string ask = target.Domain ?? target.Company;
                if (searched.Contains(ask) || FormerEmployers.Of(target.Company, target.Domain) is not null)
                {
                    continue;
                }
                LeaderAnswer answer;
                try
                {
                    answer = await finder.LeadersAsync(new LeaderQuery(target.Domain, target.Domain is null ? target.Company : null), ct);
                }
                catch (FinderRefusedException wall)
                {
                    stopped = wall.Reason;
                    break;
                }
                asked.Add(ask);
                searched.Add(ask);
                used += answer.Charged;
                if (answer.Leader is not { } leader)
                {
                    continue;
                }
                string domain = CompanyKey.Of(leader.Email);
                if ((target.Domain is not null && domain != target.Domain) || AddressSearch.Refuse(new FoundAddress(leader.Email, leader.SourceUrl), domain) is not null
                    || await mx.HasMxAsync(domain, ct) != true)
                {
                    dropped++;
                    continue;
                }
                await WriteAsync(target, leader, domain, taken ??= await new LinkCodes(store).TakenAsync(ct), now, ct);
                found[target.Kind]++;
                research += researched.Contains(ask) ? 1 : 0;
            }
        }
        finally
        {
            if (asked.Count > 0)
            {
                await store.EnsureFolderAsync("campaign/finder", CancellationToken.None);
                await store.WriteAsync(countPath, Encoding.UTF8.GetBytes(used.ToString(CultureInfo.InvariantCulture)), CancellationToken.None);
                await store.WriteAsync(searchedPath, Encoding.UTF8.GetBytes(string.Join('\n', searched) + "\n"), CancellationToken.None);
            }
        }
        string line = string.Create(CultureInfo.InvariantCulture,
            $"domain search: {asked.Count} asked for {room} room, {found.Values.Sum()} found ({found[LeaderKind.Applied]} Track A, {found[LeaderKind.Posted]} posted, {found[LeaderKind.Cold]} cold), {dropped} dropped, {used} of {MonthCap} this month{(research > 0 ? $", {research} from the research list" : string.Empty)}");
        return stopped is null ? line : $"{line}, stopped: {stopped}";
    }

    /// <summary>
    /// The book's targets, then the research list's companies the book does not already name (ResearchList), as cold rows:
    /// the list is asked about only when the week's applications, the fresh postings and the book leave the room short,
    /// because the pass stops once the room is full.
    /// </summary>
    private async Task<IReadOnlyList<LeaderTarget>> TargetsAsync(DateTimeOffset now, DateTime local, CancellationToken ct)
    {
        var targets = (await book.TargetsAsync(now, ct)).ToList();
        researched.Clear();
        if (!await store.ExistsAsync(ResearchList.Path, ct))
        {
            return targets;
        }
        var known = targets.Select(target => target.Domain ?? target.Company).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var company in ResearchList.Usable(Encoding.UTF8.GetString(await store.ReadAsync(ResearchList.Path, ct)), DateOnly.FromDateTime(local)))
        {
            if (known.Add(company.Domain) && !targets.Any(target => ApplicationCap.Same(target.Company, company.Company)))
            {
                researched.Add(company.Domain);
                targets.Add(new LeaderTarget(LeaderKind.Cold, company.Company, company.Domain, null, null, null));
            }
        }
        return targets;
    }

    private readonly HashSet<string> researched = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the pass wrote a row the send can take today: a Track A or posted row (a cold one waits on its WhatTheyDo).</summary>
    public static bool WroteSendable(string line) => SendableFound().Match(line) is { Success: true } m && (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) > 0;

    private async Task WriteAsync(LeaderTarget target, FoundLeader leader, string domain, HashSet<string> taken, DateTimeOffset now, CancellationToken ct)
    {
        string name = $"{leader.FirstName} {leader.LastName}".Trim();
        string code = RefCodes.New(taken);
        await new LinkCodes(store).SpoolAsync(code, name, target.Company, "Email", "", Lane, now, ct);
        var links = new SpoolLinks($"{SpoolLinks.Yard}/resume?src=email&r={code}", Portfolio.Link(code), $"{SpoolLinks.Yard}/api/go/github?r={code}",
            $"{SpoolLinks.Yard}/api/go/linkedin?r={code}", $"{SpoolLinks.Yard}/?doc=author&r={code}");
        string? posting = target.PostingUrl ?? (target.Kind == LeaderKind.Applied && target.RoleTitle is { } role ? await book.PostingUrlAsync(domain, role, ct) : null);
        var lead = new SpoolLead
        {
            CompanyKey = domain, Track = target.Kind == LeaderKind.Cold ? "B" : "A", Company = target.Company,
            RoleTitle = target.Kind == LeaderKind.Cold ? null : target.RoleTitle, PostingUrl = posting, WhatTheyDo = "",
            FirstName = leader.FirstName, ContactName = name, ContactTitle = leader.Position, ContactEmail = leader.Email, EmailSource = leader.SourceUrl,
            AppliedAt = target.Kind == LeaderKind.Applied ? target.AppliedAt : null, RefCode = code, Links = links,
        };
        string run = target.Kind switch
        {
            LeaderKind.Applied => TrackAFeed.RunFor(Lane),
            LeaderKind.Posted => PostedFeed.RunFor(Lane, emailFirst: true),
            _ => ColdRun,
        };
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        int companyId = await book.CompanyIdAsync(new SpoolCompany(domain, null, [target.Company], "Unknown", null, null, null, null, []), run, now, ct);
        var inputs = new StrengthInputs(RemoteStance.Unknown, 0, lead.Track == "A", null, null, today, null);
        await book.SaveLeadAsync(companyId, lead, true, Strength.Score(inputs, today), Strength.Hash(inputs), run, now, ct);
    }

    [GeneratedRegex(@"(?=.*\b(vp|svp|evp|vice president|head)\b)(?=.*\b(engineering|software|technology|platform)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex VpOrHead();

    [GeneratedRegex(@"\b(cto|chief technology officer|chief technical officer|chief product (and|&) technology officer)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Cto();

    [GeneratedRegex(@"(?=.*\bdirector\b)(?=.*\b(engineering|software)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Director();

    [GeneratedRegex(@"\b(senior|sr\.?) (software )?engineering manager\b", RegexOptions.IgnoreCase)]
    private static partial Regex SeniorManager();

    [GeneratedRegex(@"\b(software )?engineering manager\b", RegexOptions.IgnoreCase)]
    private static partial Regex Manager();

    [GeneratedRegex(@"found \((\d+) Track A, (\d+) posted")]
    private static partial Regex SendableFound();
}
