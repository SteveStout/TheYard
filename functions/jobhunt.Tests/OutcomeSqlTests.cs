using System.Text.RegularExpressions;
using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The outcomes schema as files (ADR: Outcomes and reasons: the model proposes rows, code admits them): the tables' keys and checks, the link to the tracker by
/// Count with no key to jobhunt.Tracker, the one view line that holds the last-minute number equal to the Domain's,
/// and the seed script equal, row for row, to OutcomeCodes. File text only: no database is opened (RULE 79, ADR-141).
/// </summary>
public sealed partial class OutcomeSqlTests
{
    private static string Db(params string[] parts) => Path.Combine([Root(), "functions", "JobHunt.Database", .. parts]);

    private static string Table(string name) => File.ReadAllText(Db("Tables", name + ".sql"));

    [Fact]
    public void The_parent_keys_by_code_s_key_and_holds_a_pulled_call_only_beside_a_pull()
    {
        string sql = Table("Opportunity");
        Assert.Contains("CREATE TABLE [jobhunt].[Opportunity]", sql, StringComparison.Ordinal);
        Assert.Contains("CONSTRAINT [UQ_Opportunity_Key] UNIQUE ([OpportunityKey])", sql, StringComparison.Ordinal);
        Assert.Contains("[LeadTimeMinutes]   AS DATEDIFF(MINUTE, [PulledAt], [PulledEventAt])", sql, StringComparison.Ordinal);
        Assert.Contains("CHECK ([PulledEventAt] IS NULL OR [PulledAt] IS NOT NULL)", sql, StringComparison.Ordinal);
        Assert.Contains("CHECK ([ModelState] IN ('none', 'ask', 'asked', 'done'))", sql, StringComparison.Ordinal);
        Assert.Contains("[PulledEventSource] IN ('ics', 'tracker')", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("PULLED_LATE", string.Concat(Directory.GetFiles(Db("Tables"), "*.sql").Select(File.ReadAllText)), StringComparison.Ordinal);
    }

    [Fact]
    public void The_child_table_holds_one_primary_a_quote_for_every_stated_reason_and_no_rerun_twice()
    {
        string sql = Table("OpportunityReason");
        Assert.Contains("CHECK ([StatedBy] IN ('Them', 'Steve', 'Inferred'))", sql, StringComparison.Ordinal);
        Assert.Contains("CHECK ([StatedBy] = 'Inferred' OR [Quote] IS NOT NULL)", sql, StringComparison.Ordinal);
        Assert.Contains("UNIQUE ([OpportunityId], [ReasonTypeId], [EvidenceRef])", sql, StringComparison.Ordinal);
        Assert.Contains("ON [jobhunt].[OpportunityReason] ([OpportunityId]) WHERE [IsPrimary] = 1", sql, StringComparison.Ordinal);
        Assert.Contains("CHECK ([EvidenceKind] IN ('gmail', 'tracker'))", sql, StringComparison.Ordinal);
        Assert.Contains("CHECK ([Confidence] IN ('High', 'Medium', 'Low'))", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tracker_row_links_by_its_Count_alone_with_no_key_to_the_tracker_table()
    {
        string sql = Table("OpportunityEvent");
        Assert.Contains("CONSTRAINT [PK_OpportunityEvent] PRIMARY KEY ([TrackerCount])", sql, StringComparison.Ordinal);
        Assert.Contains("[TrackerCount]  int", sql, StringComparison.Ordinal);
        foreach (string file in Directory.GetFiles(Db("Tables"), "*.sql"))
        {
            Assert.DoesNotContain("REFERENCES [jobhunt].[Tracker]", File.ReadAllText(file), StringComparison.Ordinal);
        }
        Assert.Contains("CHECK ([Id] = 1)", Table("OutcomeState"), StringComparison.Ordinal);
        Assert.Contains("CHECK ([Verdict] IN ('pending', 'admitted', 'refused'))", Table("OutcomeStaging"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_last_minute_number_is_written_once_in_the_views_and_equals_the_Domain_s()
    {
        string views = string.Concat(Directory.GetFiles(Db("Views"), "*.sql").Select(File.ReadAllText));
        string line = LeadTime.LastMinuteMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Single(Regex.Matches(views, @"\b" + line + @"\b"));
        string latest = File.ReadAllText(Db("Views", "OpportunityLatest.sql"));
        Assert.Contains($"WHEN o.[LeadTimeMinutes] <= {line} THEN '24 to 72 h'", latest, StringComparison.Ordinal);
        Assert.Contains("b.[LeadBucket] IN ('after the call time', 'under 24 h', '24 to 72 h') THEN 1 ELSE 0 END AS [LastMinute]", latest, StringComparison.Ordinal);
        foreach (string bucket in new[] { "after the call time", "under 24 h", "24 to 72 h", "3 to 7 days", "over 7 days" })
        {
            Assert.Contains($"'{bucket}'", latest, StringComparison.Ordinal);
        }
        Assert.Contains("TRY_CONVERT(int, t.[Count])", File.ReadAllText(Db("Views", "OutcomeCoverage.sql")), StringComparison.Ordinal);
        Assert.Contains("WHERE l.[PulledAfterBooking] = 1", File.ReadAllText(Db("Views", "LastMinute.sql")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_views_only_read()
    {
        foreach (string name in new[] { "OpportunityLatest", "LastMinute", "OutcomeStats", "OutcomeCoverage" })
        {
            string sql = File.ReadAllText(Db("Views", name + ".sql"));
            Assert.Contains($"CREATE VIEW [jobhunt].[vw_{name}]", sql, StringComparison.Ordinal);
            Assert.DoesNotMatch(@"\b(INSERT|UPDATE|DELETE|MERGE)\b", sql);
        }
    }

    [Fact]
    public void The_seed_script_is_the_Domain_s_codes_row_for_row_and_stays_out_of_the_build()
    {
        string seed = File.ReadAllText(Db("Seeds", "outcomes-seed.sql"));
        var stages = Rows(seed, "Stage").Select(r => (int.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture), r[1], r[2])).ToList();
        Assert.Equal(OutcomeCodes.Stages.Select(s => (s.Id, s.Code, s.Name)), stages);
        var outcomes = Rows(seed, "OutcomeType").Select(r => (int.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture), r[1], r[2], r[3] == "1")).ToList();
        Assert.Equal(OutcomeCodes.Outcomes.Select(o => (o.Id, o.Code, o.Label, o.IsClosed)), outcomes);
        var reasons = Rows(seed, "ReasonType").Select(r => (int.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture), r[1], r[2], r[3], r[4] == "NULL" ? "" : r[4])).ToList();
        Assert.Equal(OutcomeCodes.Reasons.Select(r => (r.Id, r.Code, r.Category, r.Label, string.Join('|', r.Cues))), reasons);
        Assert.Contains("INSERT INTO [jobhunt].[OutcomeState] ([Id], [PlannedThroughCount]) VALUES (1, 0)", seed, StringComparison.Ordinal);
        Assert.Contains("<Build Remove=\"Seeds\\**\" />", File.ReadAllText(Db("JobHunt.Database.sqlproj")), StringComparison.Ordinal);
    }

    /// <summary>The VALUES rows of one MERGE in the seed, each cell unquoted.</summary>
    private static List<string[]> Rows(string seed, string table)
    {
        int at = seed.IndexOf($"MERGE [jobhunt].[{table}]", StringComparison.Ordinal);
        string block = seed[at..seed.IndexOf(") AS s (", at, StringComparison.Ordinal)];
        return [.. ValuesRow().Matches(block).Select(m => Cell().Matches(m.Groups[1].Value).Select(c => c.Groups["q"].Success ? c.Groups["q"].Value : c.Groups["v"].Value).ToArray())];
    }

    [GeneratedRegex(@"^\s*\((.*)\),?\s*$", RegexOptions.Multiline)]
    private static partial Regex ValuesRow();

    [GeneratedRegex(@"N?'(?<q>[^']*)'|(?<v>[A-Z0-9]+)")]
    private static partial Regex Cell();

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "functions", "JobHunt.Database")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("functions/JobHunt.Database not found above " + AppContext.BaseDirectory);
    }
}
