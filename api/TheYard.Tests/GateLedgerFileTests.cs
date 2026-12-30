using System.Text.Json;
using TheYard.Api.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// The five gate files as the releases route reads them (ADR: The factory page leads with the gates), on planted files: a
/// gate's row with its report lines and where each reads from, a card with a record, a carried pass, its review, ratchet
/// and coverage, a card with no record, a stopped run once per run id newest first with its lane and commit never read,
/// CodeRabbit's word as the page says it with fixed and answered only where tracked, the quality history from the
/// ratchet's first version only, a row of the wrong shape dropped, and a read kept until a file changes. Every name and
/// number is made up.
/// </summary>
public sealed class GateLedgerFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "gate-ledger-" + Guid.NewGuid().ToString("N"));

    public GateLedgerFileTests() => Directory.CreateDirectory(_folder);

    /// <summary>The planted files go with the case that planted them.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    private const string Gates = """
        {"gates": [
          {"id": "dotnet", "name": ".NET", "checks": "Every test.", "from": {"kind": "verdict", "jobs": ["dotnet"], "keys": ["xunit"]}, "reading": "tests",
           "count": ["xunit-sqlite"], "unit": "tests", "line": 3, "tab": 2, "record": "adr-rules", "since": "", "retired": "",
           "items": [{"at": 4, "name": ".NET tests", "note": "on SQLite", "suite": "xunit-sqlite"}, {"at": 1, "name": ".NET format", "note": "", "checks": ["dotnet format"]}]},
          {"id": "ratchet", "name": "Quality ratchet", "checks": "Numbers.", "from": {"kind": "verdict", "jobs": [], "keys": ["quality"]}, "reading": "ratchet",
           "stops": "counted under Front end", "line": 7, "tab": 6, "record": "adr-ratchet", "since": "9.0.4.115", "retired": "9.0.9.0",
           "items": [{"at": 11, "name": "Quality ratchet", "note": "", "ratchet": true}, {"at": 13, "name": "Coverage", "note": "", "coverage": true}, {"at": 12, "name": "CodeRabbit", "note": "", "review": true}]},
          {"name": "no id"}
        ]}
        """;

    [Fact]
    public void A_gate_row_keeps_its_places_its_sources_and_its_report_lines_in_card_order()
    {
        var gates = GateLedgerFile.Parse(Json(Gates), null, null, null, null).Gates;

        Assert.Equal(2, gates.Count);
        var dotnet = gates[0];
        Assert.Equal(("verdict", "dotnet", "xunit", 3, 2), (dotnet.FromKind, dotnet.Jobs[0], dotnet.Keys[0], dotnet.Line!.Value, dotnet.Tab!.Value));
        Assert.Null(dotnet.Since);
        Assert.Null(dotnet.Retired);
        Assert.Equal([1, 4], dotnet.Items.Select(item => item.At));
        Assert.Equal("xunit-sqlite", dotnet.Items[1].Suite);
        Assert.Equal(["dotnet format"], dotnet.Items[0].Checks);
        var ratchet = gates[1];
        Assert.Equal(("9.0.4.115", "9.0.9.0", "counted under Front end"), (ratchet.Since, ratchet.Retired, ratchet.Stops));
        Assert.Equal(["ratchet", "review", "coverage"], ratchet.Items.Select(item => item.Reads));
    }

    [Fact]
    public void A_card_reads_its_record_its_carried_pass_and_what_was_written_beside_it_and_one_with_no_record_has_none()
    {
        var cards = GateLedgerFile.Parse(null, Json("""
            {"rows": [
              {"version": "9.0.5.10", "commit": null, "runId": 77, "ranAt": "2026-12-30T06:55:04Z", "gateSeconds": 1960,
               "checks": [{"name": "Prettier", "passed": true, "seconds": 9}],
               "suites": [{"id": "vitest", "passed": 10, "failed": 0, "seconds": 3}, {"id": "xunit-cosmos", "passed": 30, "failed": 0, "seconds": 9, "carried": "9.0.5.9"}],
               "recordSha256": "ab", "review": {"said": "rate limited", "critical": 0, "major": 1, "minor": 2, "trivial": 3},
               "ratchet": {"held": 14, "of": 15}, "coverage": {"lines": 95.1, "branches": 85.9}, "attested": null},
              {"version": "9.0.5.9", "commit": "abcdef12", "runId": null, "ranAt": null, "gateSeconds": null, "checks": null, "suites": null,
               "recordSha256": null, "review": null, "ratchet": null, "coverage": null, "attested": false},
              {"version": "not a version"}
            ]}
            """), null, null, null).Cards;

        Assert.Equal(["9.0.5.9", "9.0.5.10"], cards.Select(card => card.Version));
        var none = cards[0];
        Assert.False(none.HasRecord);
        Assert.False(none.Failed);
        Assert.False(none.Attested);
        var newest = cards[1];
        Assert.True(newest.HasRecord);
        Assert.Equal((77L, 1960), (newest.RunId!.Value, newest.GateSeconds!.Value));
        Assert.Equal("9.0.5.9", newest.Suites![1].Carried);
        Assert.Null(newest.Suites[0].Carried);
        Assert.Equal(("rate limited", 1, 2, 3), (newest.Review!.Said, newest.Review.Major, newest.Review.Minor, newest.Review.Trivial));
        Assert.Equal((14, 15), (newest.Ratchet!.Held, newest.Ratchet.Of));
        Assert.Equal((95.1, 85.9), (newest.Coverage!.Lines, newest.Coverage.Branches));
        Assert.Null(newest.Attested);
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 6, 55, 4, TimeSpan.Zero), newest.RanAt);
    }

    [Fact]
    public void A_stopped_run_is_read_once_newest_first_without_its_lane_or_commit()
    {
        var stops = GateLedgerFile.Parse(null, null, Json("""
            {"rows": [
              {"run": 1, "version": "9.0.5.1", "lane": "example1230", "sha": "aaaaaaaa", "at": "2026-12-01T10:00:00Z", "failed": []},
              {"run": 3, "version": "9.0.5.3", "sha": "cccccccc", "at": "2026-12-03T10:00:00Z", "failed": ["dotnet", "browser 1 of 2"]},
              {"run": 3, "version": "9.0.5.3", "at": "2026-12-03T10:00:00Z", "failed": ["dotnet"]},
              {"run": "two", "version": "9.0.5.2", "at": "2026-12-02T10:00:00Z"}
            ]}
            """), null, null).Stops;

        Assert.Equal([3L, 1L], stops.Select(stop => stop.Run));
        Assert.Equal(["dotnet", "browser 1 of 2"], stops[0].Failed);
        Assert.Empty(stops[1].Failed);
        Assert.DoesNotContain("example1230", JsonSerializer.Serialize(stops), StringComparison.Ordinal);
        Assert.DoesNotContain("aaaaaaaa", JsonSerializer.Serialize(stops), StringComparison.Ordinal);
    }

    [Fact]
    public void A_review_row_is_worded_as_the_page_says_it_and_fixed_is_read_only_where_it_was_tracked()
    {
        var reviews = GateLedgerFile.Parse(null, null, null, Json("""
            {"rows": [
              {"version": "9.0.5.2", "at": "2026-12-02T10:00:00Z", "reviewed": "not reviewed, no completed review inside the ceiling", "findings": {}},
              {"version": "9.0.5.1", "at": "2026-12-01T10:00:00Z", "reviewed": "full", "findings": {"critical": 1, "major": 2, "minor": 3, "trivial": 4}, "fixed": 5, "answered_as_wrong": 1},
              {"version": "9.0.5.3", "at": "2026-12-03T10:00:00Z", "reviewed": "rate limited, retried"},
              {"version": "9.0.5.4"}
            ]}
            """), null).Reviews;

        Assert.Equal(["9.0.5.1", "9.0.5.2", "9.0.5.3"], reviews.Select(row => row.Version));
        Assert.Equal(["reviewed", "not reviewed", "rate limited"], reviews.Select(row => row.Said));
        Assert.Equal((1, 2, 3, 4, 5, 1), (reviews[0].Critical, reviews[0].Major, reviews[0].Minor, reviews[0].Trivial, reviews[0].Fixed!.Value, reviews[0].Wrong!.Value));
        Assert.Null(reviews[1].Fixed);
        Assert.Null(reviews[2].Wrong);
    }

    [Fact]
    public void The_quality_history_is_read_from_the_ratchets_first_version_and_only_its_measured_rows()
    {
        var quality = GateLedgerFile.Parse(null, null, null, null, Json("""
            {"first_ratchet_version": "9.0.4.115", "rows": [
              {"version": "9.0.4.100", "date": "2026-10-20", "source": "quality.py", "numbers": {"blocking_waits": 3}},
              {"version": "", "date": "2026-10-21", "source": "pre-scan", "numbers": {"blocking_waits": 2}},
              {"version": "9.0.4.115", "date": "2026-10-29", "source": "quality.py", "numbers": {"blocking_waits": 1, "note": "not a number"}},
              {"version": "9.0.4.116", "date": "2026-10-30", "source": "quality.py", "numbers": {"blocking_waits": 0}}
            ]}
            """)).Quality;

        Assert.Equal(["9.0.4.115", "9.0.4.116"], quality.Select(row => row.Version));
        Assert.Equal(1, quality[0].Numbers["blocking_waits"]);
        Assert.False(quality[0].Numbers.ContainsKey("note"));
        Assert.Equal("2026-10-30", quality[1].Date);
    }

    [Fact]
    public void A_version_orders_as_four_numbers()
    {
        Assert.True(GateLedgerFile.Order("9.0.5.10").CompareTo(GateLedgerFile.Order("9.0.5.9")) > 0);
        Assert.True(GateLedgerFile.Order("9.0.6.0").CompareTo(GateLedgerFile.Order("9.0.5.400")) > 0);
        Assert.Equal((0, 0, 0, 0), GateLedgerFile.Order("not a version"));
    }

    [Fact]
    public void A_read_is_kept_until_a_file_changes_and_a_missing_or_broken_file_reads_as_empty()
    {
        var ledger = new GateLedgerFile(_folder);
        Assert.Empty(ledger.Read().Cards);
        File.WriteAllText(Path.Combine(_folder, "gate-reds.json"), "not json");
        Assert.Empty(ledger.Read().Stops);

        File.WriteAllText(Path.Combine(_folder, "gate-cards.json"), """{"rows": [{"version": "9.0.5.1", "suites": null}]}""");
        var first = ledger.Read();
        Assert.Single(first.Cards);
        Assert.Same(first, ledger.Read());

        File.WriteAllText(Path.Combine(_folder, "gate-cards.json"), """{"rows": [{"version": "9.0.5.1", "suites": null}, {"version": "9.0.5.2", "suites": []}]}""");
        Assert.Equal(2, ledger.Read().Cards.Count);
    }
}
