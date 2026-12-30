using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The public signed proof (ADR: A public signed proof for each release). CI's last job, attest, signs
/// data/test-results.json for the commit CI on main tested, and GitHub keeps the signature in a public log for good.
/// So the job runs on a push to main and nowhere else (a pull request or a run started by hand would sign another ref
/// or another commit), it needs every suite job in the file (a signature says CI on main passed), it can never turn
/// the run red (a red CI holds the next promote), it asks only for the permissions the action needs, and it never
/// moves into the gate workflow, which a ready branch supplies itself.
/// </summary>
public sealed class CiSignedProofTests
{
    private static string Attest()
    {
        var jobs = CiReadyBranchTests.Jobs();
        Assert.True(jobs.ContainsKey("attest"), "ci.yml should have an attest job");
        return jobs["attest"];
    }

    private static string Workflow(string name) =>
        File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", name)).ReplaceLineEndings("\n");

    [Fact]
    public void It_signs_on_a_push_to_main_and_on_nothing_else()
    {
        string condition = Assert.Single(CiReadyBranchTests.OwnLines(Attest(), "if"));

        Assert.Equal("    if: github.event_name == 'push' && github.ref == 'refs/heads/main'", condition.TrimEnd());
    }

    /// <summary>
    /// Read from the file, so a suite job added later and left out of attest's needs fails here rather than letting
    /// a release be signed before that suite has passed.
    /// </summary>
    [Fact]
    public void It_needs_every_other_job_in_the_file_and_comes_last()
    {
        var jobs = CiReadyBranchTests.Jobs();
        string needs = Assert.Single(CiReadyBranchTests.OwnLines(Attest(), "needs"));
        var named = Regex.Match(needs, @"needs: \[([^\]]*)\]").Groups[1].Value
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.Ordinal);
        var others = jobs.Keys.Where(key => key != "attest").ToHashSet(StringComparer.Ordinal);

        Assert.True(others.Count >= 7, $"ci.yml should hold seven suite jobs beside attest; it holds {others.Count}");
        Assert.Equal(others.OrderBy(key => key, StringComparer.Ordinal), named.OrderBy(key => key, StringComparer.Ordinal));
        string ci = Workflow("ci.yml");
        string after = ci[ci.IndexOf("\n  attest:\n", StringComparison.Ordinal)..][1..];
        Assert.Single(Regex.Matches(after, @"^  [a-z0-9-]+:$", RegexOptions.Multiline));
    }

    /// <summary>
    /// The job and the signing step both carry continue-on-error, so neither a failed checkout nor a refused signature
    /// can turn CI on main red; the line-stop reads the run's conclusion.
    /// </summary>
    [Fact]
    public void It_cannot_turn_the_run_red()
    {
        string job = Attest();

        Assert.Equal("    continue-on-error: true", Assert.Single(CiReadyBranchTests.OwnLines(job, "continue-on-error")).TrimEnd());
        Assert.Contains("        uses: actions/attest@v4\n        continue-on-error: true\n        with:\n          subject-path: data/test-results.json\n", job, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(job, @"uses: actions/attest@"));
    }

    [Fact]
    public void Its_permissions_are_its_own_and_the_fewest_the_action_asks_for()
    {
        string job = Attest();

        Assert.Contains("    permissions:\n      contents: read\n      id-token: write\n      attestations: write\n    steps:\n", job, StringComparison.Ordinal);
        Assert.DoesNotContain("artifact-metadata", job, StringComparison.Ordinal);
        Assert.DoesNotContain("contents: write", job, StringComparison.Ordinal);

        string ci = Workflow("ci.yml");
        Assert.Contains("\npermissions:\n  contents: read\n\n", ci, StringComparison.Ordinal);
        foreach (var (name, other) in CiReadyBranchTests.Jobs().Where(entry => entry.Key != "attest"))
        {
            Assert.False(other.Contains("id-token", StringComparison.Ordinal), $"ci.yml's {name} job should not mint a signing token");
            Assert.False(other.Contains("attestations:", StringComparison.Ordinal), $"ci.yml's {name} job should not write attestations");
        }
    }

    /// <summary>A ready branch supplies its own gate.yml, and its name would go into the public log for good.</summary>
    [Fact]
    public void Nothing_signs_from_the_gate()
    {
        string gate = Workflow("gate.yml");

        Assert.DoesNotContain("actions/attest", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("attestations: write", gate, StringComparison.Ordinal);
    }
}
