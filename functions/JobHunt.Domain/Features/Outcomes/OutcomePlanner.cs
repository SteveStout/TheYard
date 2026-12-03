using System.Globalization;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The plan step of the outcomes pass, pure: the tracker rows above the watermark, read in Count order, each linked to at
/// most one opportunity by the first rule that hits (the row is the application; it names that opportunity's requisition;
/// it names the application's Count; it shares a Gmail thread or message with a linked row; it is the only open
/// opportunity at that company on its day), a new opportunity started by an application, a booked call or a person
/// writing in, then code's own rules (OutcomeRules). Everything else stays unlinked and is counted. Never a guess.
/// </summary>
public sealed class OutcomePlanner
{
    private readonly Dictionary<string, OpportunityDraft> _byKey = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _linked = [];
    private readonly Dictionary<string, string> _byMessage = new(StringComparer.Ordinal);
    private readonly List<ReasonRow> _reasons = [];
    private readonly List<EventLink> _newEvents = [];
    private readonly List<ReasonRow> _newReasons = [];
    private readonly List<string> _merges = [];
    private readonly SortedDictionary<string, int> _byRule = new(StringComparer.Ordinal);
    private readonly CompanyHints _hints;
    private readonly string _batch;
    private readonly IReadOnlyList<PairedEmail> _emails;

    /// <summary>A planner over what the tables already hold.</summary>
    /// <param name="opportunities">The opportunities in the table.</param>
    /// <param name="events">The links in the table.</param>
    /// <param name="reasons">The reasons in the table.</param>
    /// <param name="hints">The agencies and parents the tracker's cells name.</param>
    /// <param name="batch">This pass's stamp.</param>
    /// <param name="emails">The campaign's real sends that name an application's Count, for RULE 87's tag; none when null.</param>
    public OutcomePlanner(IEnumerable<OpportunityDraft> opportunities, IEnumerable<EventLink> events, IEnumerable<ReasonRow> reasons, CompanyHints hints, string batch, IEnumerable<PairedEmail>? emails = null)
    {
        _emails = [.. emails ?? []];
        foreach (var opp in opportunities)
        {
            opp.Changed = false;
            _byKey[opp.Key] = opp;
        }
        foreach (var link in events)
        {
            _linked[link.TrackerCount] = link.OpportunityKey;
        }
        _reasons.AddRange(reasons);
        _hints = hints;
        _batch = batch;
    }

    /// <summary>Plans the rows above the watermark, at most <paramref name="max"/> of them, and says what it decided.</summary>
    /// <param name="master">The master's data rows, header left out or not.</param>
    /// <param name="watermark">The highest Count already planned.</param>
    /// <param name="max">The most rows to plan in this call.</param>
    /// <param name="today">The Central day, for the silence rule.</param>
    public OutcomePlan Plan(IReadOnlyList<string[]> master, int watermark, int max, DateOnly today)
    {
        var rows = master.Select(OutcomeRow.Read).OfType<OutcomeRow>().OrderBy(r => r.Count).ToList();
        foreach (var row in rows.Where(r => _linked.ContainsKey(r.Count)))
        {
            Remember(row, _linked[row.Count]);
            if (_byKey.TryGetValue(_linked[row.Count], out var known) && row.Day is { } seen && seen > known.LastEvent)
            {
                known.LastEvent = seen;
            }
        }
        var batch = rows.Where(r => r.Count > watermark).Take(Math.Max(0, max)).ToList();
        int through = watermark, unlinked = 0;
        foreach (var row in batch)
        {
            through = row.Count;
            if (_linked.ContainsKey(row.Count))
            {
                continue;
            }
            if (Link(row) is not { } hit)
            {
                unlinked++;
                continue;
            }
            Tally(hit.Rule);
            _linked[row.Count] = hit.Opp.Key;
            _newEvents.Add(new EventLink(row.Count, hit.Opp.Key, hit.Rule));
            Remember(row, hit.Opp.Key);
            if (row.Day is { } day && day > hit.Opp.LastEvent)
            {
                hit.Opp.LastEvent = day;
                hit.Opp.Changed = true;
            }
            if (OutcomeRules.Apply(hit.Opp, row) is { } reason)
            {
                Add(reason);
            }
        }
        bool caughtUp = rows.Count == 0 || through >= rows[^1].Count;
        if (caughtUp)
        {
            foreach (var opp in _byKey.Values)
            {
                int last = _linked.Where(l => l.Value == opp.Key).Select(l => l.Key).DefaultIfEmpty(0).Max();
                if (OutcomeRules.Silence(opp, last, today) is { } silent)
                {
                    Add(silent);
                }
            }
        }
        OutreachTagging.Apply(_byKey, _linked, rows, master, _emails, today);
        foreach (var opp in _byKey.Values.Where(o => o.Changed))
        {
            opp.BatchId = _batch;
        }
        var touched = _byKey.Values.Where(o => o.Changed).ToList();
        var primaries = touched.Select(o => (o.Key, Primary: OutcomeRules.Primary(_reasons.Where(r => r.OpportunityKey == o.Key), o.OutcomeCode)))
            .Where(p => p.Primary is not null).ToDictionary(p => p.Key, p => p.Primary!, StringComparer.Ordinal);
        return new OutcomePlan(touched, _newEvents, _newReasons, primaries, _merges, _byRule, through, batch.Count, unlinked, caughtUp);
    }

    private (OpportunityDraft Opp, string Rule)? Link(OutcomeRow row)
    {
        if (row.IsPostOrRecord)
        {
            return null;
        }
        var company = OutcomeCompany.Read(row.Company, _hints);
        string? companyKey = company is null ? null : Canon(company.Key);
        if (company is not null && companyKey is not null && row.Day is { } day && row.IsApplication)
        {
            return (Application(row, company, companyKey, day), "application");
        }
        if (companyKey is not null && row.ReqId is { } req && _byKey.TryGetValue(OpportunityKeys.Key(companyKey, req, "", default), out var byReq))
        {
            return (byReq, "requisition");
        }
        foreach (int count in row.BackRefs)
        {
            if (_linked.TryGetValue(count, out string? key))
            {
                return (_byKey[key], "backref");
            }
        }
        foreach (string id in row.GmailIds)
        {
            if (_byMessage.TryGetValue(id, out string? key))
            {
                return (_byKey[key], "thread");
            }
        }
        if (companyKey is null || row.Day is not { } on)
        {
            return null;
        }
        var open = _byKey.Values.Where(o => o.CompanyKey == companyKey && o.FirstContact <= on && (o.IsOpen || o.OutcomeAt is { } closed && OutcomeClock.Noon(on) <= closed)).ToList();
        if (open.Count == 1)
        {
            return (open[0], "only-open");
        }
        if (open.Count == 0 && (row.IsBooked || (row.IsHumanInbound && row.Role.Length > 0)))
        {
            var opp = Start(row, company!, companyKey, on, row.IsBooked ? 3 : 1);
            return (opp, "start");
        }
        return null;
    }

    private OpportunityDraft Application(OutcomeRow row, CompanyName company, string companyKey, DateOnly day)
    {
        string role = OpportunityKeys.NormalRole(row.Role, companyKey);
        if (row.ReqId is { } req)
        {
            return _byKey.TryGetValue(OpportunityKeys.Key(companyKey, req, role, day), out var same) ? same : Start(row, company, companyKey, day, 2);
        }
        var joins = _byKey.Values.Where(o => o.CompanyKey == companyKey && role.Length > 0 && o.RoleKey == role && OpportunityKeys.InWindow(o.LastEvent, day))
            .OrderByDescending(o => o.IsOpen).ThenByDescending(o => o.LastEvent).FirstOrDefault();
        return joins ?? Start(row, company, companyKey, day, 2);
    }

    private OpportunityDraft Start(OutcomeRow row, CompanyName company, string companyKey, DateOnly day, int stage)
    {
        string role = OpportunityKeys.NormalRole(row.Role, companyKey);
        string key = OpportunityKeys.Key(companyKey, row.ReqId, role, day);
        if (_byKey.TryGetValue(key, out var existing))
        {
            return existing;
        }
        var opp = new OpportunityDraft
        {
            Key = key,
            Company = company.Company,
            CompanyKey = companyKey,
            Agency = company.Agency,
            RoleTitle = row.Role.Length > 0 ? row.Role : null,
            RoleKey = role,
            ReqId = row.ReqId,
            Source = Channel(row.Communication),
            FirstContact = day,
            LastEvent = day,
            StageId = stage,
            BatchId = _batch,
            Changed = true,
        };
        _byKey[key] = opp;
        return opp;
    }

    private string Canon(string key)
    {
        if (key.Length == 0 || _byKey.Values.Any(o => o.CompanyKey == key))
        {
            return key;
        }
        string flat = key.Replace(" ", string.Empty, StringComparison.Ordinal);
        var alias = _byKey.Values.Select(o => o.CompanyKey).Distinct(StringComparer.Ordinal)
            .FirstOrDefault(k => k.Replace(" ", string.Empty, StringComparison.Ordinal) == flat || OneWordMore(k, key) || OneWordMore(key, k));
        if (alias is null)
        {
            return key;
        }
        _merges.Add($"{key}\t{alias}");
        return alias;
    }

    /// <summary>True when the longer key is the shorter one, of four letters or more, and exactly one word after it.</summary>
    private static bool OneWordMore(string shorter, string longer) =>
        shorter.Length >= 4 && longer.StartsWith(shorter + " ", StringComparison.Ordinal) && !longer[(shorter.Length + 1)..].Contains(' ', StringComparison.Ordinal);

    private void Remember(OutcomeRow row, string key)
    {
        foreach (string id in row.GmailIds)
        {
            _byMessage.TryAdd(id, key);
        }
    }

    private void Add(ReasonRow reason)
    {
        if (_reasons.Any(r => r.OpportunityKey == reason.OpportunityKey && r.ReasonCode == reason.ReasonCode && r.EvidenceRef == reason.EvidenceRef))
        {
            return;
        }
        _reasons.Add(reason);
        _newReasons.Add(reason);
    }

    private void Tally(string rule) => _byRule[rule] = _byRule.GetValueOrDefault(rule) + 1;

    private static string? Channel(string cell)
    {
        string value = cell.Trim();
        return value.Length == 0 ? null : (TrackerChannel.IsChannel(value) ? value : TrackerChannel.ChannelOf(value) ?? value) is var c && c.Length > 40 ? c[..40] : c;
    }
}

/// <summary>What one plan call decided.</summary>
/// <param name="Touched">The opportunities to write: new or changed.</param>
/// <param name="Events">The new links.</param>
/// <param name="Reasons">The new reasons code wrote.</param>
/// <param name="Primaries">The primary reason of each touched opportunity that has one.</param>
/// <param name="Merges">Company keys joined by prefix or alias, "key, tab, the key it joined".</param>
/// <param name="ByRule">Links made, by rule.</param>
/// <param name="PlannedThrough">The highest Count read: the new watermark once the writes commit.</param>
/// <param name="Read">Rows read above the old watermark.</param>
/// <param name="Unlinked">Rows read that no rule linked.</param>
/// <param name="CaughtUp">True when the call read to the master's last Count.</param>
public sealed record OutcomePlan(
    IReadOnlyList<OpportunityDraft> Touched, IReadOnlyList<EventLink> Events, IReadOnlyList<ReasonRow> Reasons,
    IReadOnlyDictionary<string, ReasonRow> Primaries, IReadOnlyList<string> Merges, IReadOnlyDictionary<string, int> ByRule,
    int PlannedThrough, int Read, int Unlinked, bool CaughtUp)
{
    /// <summary>The plan's counts as one line: read, linked by rule, unlinked, new and touched opportunities, reasons.</summary>
    public string Line() =>
        string.Create(CultureInfo.InvariantCulture, $"read {Read} through {PlannedThrough} linked {Events.Count} ({string.Join(", ", ByRule.Select(r => $"{r.Key} {r.Value}"))}) unlinked {Unlinked} opportunities {Touched.Count} new {Touched.Count(t => t.Id is null)} reasons {Reasons.Count} ask {Touched.Count(t => t.ModelState == "ask")} merges {Merges.Count}");
}
