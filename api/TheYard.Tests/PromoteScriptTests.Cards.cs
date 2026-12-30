namespace TheYard.Tests;

/// <summary>
/// The gate cards (ADR: The factory page leads with the gates): promote.sh runs <c>scripts/gate_cards.py append</c> with
/// the real python after the record is written, so the release joins data/gate-cards.json in the commit main moves to,
/// and the row below it gains main's commit, which no release can name for itself. A file the promote writes into must
/// also pass its allowlist, or every promote after the file lands is refused as a stray.
/// </summary>
public sealed partial class PromoteScriptTests
{
    // #region the-gate-cards
    /// <summary>The python on the path before the stand-ins, which the stand-in hands the cards' writer to; empty when there is none.</summary>
    private static string RealPython()
    {
        var (code, output) = Run(Path.GetTempPath(), "bash", "-c \"command -v python3\"");
        return code == 0 ? output.Trim() : "";
    }

    private const string Record = """{"version":"1.0.4.106","ranAt":"2026-12-30T06:55:04Z","gateSeconds":1960,"runId":4242,"checks":[{"name":"Prettier","passed":true,"seconds":9}],"suites":[{"id":"vitest","passed":12,"failed":0,"skipped":0,"seconds":3,"tests":[]},{"id":"xunit-cosmos","passed":30,"failed":0,"skipped":0,"seconds":9,"carried":"1.0.4.105","tests":[]}]}""";

    private const string Cards = """
        {
          "about": "cards",
          "rows": [
            {"version": "1.0.4.104", "commit": "aaaaaaaa", "runId": null, "ranAt": null, "gateSeconds": null, "checks": [], "suites": [], "recordSha256": "00", "review": null, "ratchet": null, "coverage": null, "attested": false},
            {"version": "1.0.4.105", "commit": null, "runId": null, "ranAt": null, "gateSeconds": null, "checks": [], "suites": [], "recordSha256": "00", "review": null, "ratchet": null, "coverage": null, "attested": false}
          ]
        }

        """;

    /// <summary>A green promote folds this release's card into the commit it moves main to, and names main's commit on the row below.</summary>
    [Fact]
    public void A_promote_writes_the_release_card_and_names_the_commit_below_it()
    {
        string python = RealPython();
        if (OperatingSystem.IsWindows() || python.Length == 0)
        {
            return;
        }
        Main();
        Write("data/gate-cards.json", Cards);
        Git("add -A");
        Git("commit -q -m cards");
        Git("push -q origin main");
        string below = Git("rev-parse HEAD")[..8];
        Write("data/test-results.json", Record);
        Version("1.0.4.106");

        var (code, output) = Promote("1.0.4.106", env: new Dictionary<string, string>(StringComparer.Ordinal) { ["REAL_PYTHON"] = python });

        Assert.True(code == 0, output);
        Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
        string landed = Git("show HEAD:data/gate-cards.json");
        Assert.Contains($"{{\"version\": \"1.0.4.105\", \"commit\": \"{below}\"", landed, StringComparison.Ordinal);
        Assert.Contains("{\"version\": \"1.0.4.106\", \"commit\": null, \"runId\": 4242", landed, StringComparison.Ordinal);
        // The carried pass keeps the release whose gate ran it, and a pass this gate ran says nothing of the kind.
        Assert.Contains("{\"id\": \"xunit-cosmos\", \"passed\": 30, \"failed\": 0, \"seconds\": 9, \"carried\": \"1.0.4.105\"}", landed, StringComparison.Ordinal);
        Assert.Contains("{\"id\": \"vitest\", \"passed\": 12, \"failed\": 0, \"seconds\": 3}", landed, StringComparison.Ordinal);
        Assert.Contains("the results folded into the commit", output, StringComparison.Ordinal);
    }
    // #endregion the-gate-cards
}
