using System.Diagnostics;
using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// Commits on main are signed in the promote job (ADR: Commits on main are signed in the promote job): one step before
/// Promote in <c>.github/workflows/gate.yml</c>, run only when the secret exists, turns signing on for the amend
/// <c>scripts/promote.sh</c> makes, and a key that will not sign leaves the version unsigned with one warning, never
/// a stopped promote. The secret's name is read only in an <c>env:</c> line and the step never prints it. The step's
/// own script is run here against a throwaway key in a scratch repository, so the amend is proved signed.
/// </summary>
public class CommitSigningWorkflowTests
{
    private static string Gate() =>
        File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "gate.yml")).ReplaceLineEndings("\n");

    /// <summary>The promote job, from its key to the next job's key.</summary>
    private static string PromoteJob()
    {
        string gate = Gate();
        int start = gate.IndexOf("\n  promote:\n", StringComparison.Ordinal);
        Assert.True(start > 0, "gate.yml should hold the promote job");
        var next = Regex.Match(gate[(start + 1)..], @"\n  [a-z-]+:\n");
        return next.Success ? gate[start..(start + 1 + next.Index)] : gate[start..];
    }

    /// <summary>The signing step, from its region's start to its end.</summary>
    private static string Step()
    {
        string job = PromoteJob();
        int start = job.IndexOf("# #region signing", StringComparison.Ordinal);
        int end = job.IndexOf("# #endregion signing", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "the promote job should hold the signing region");
        return job[start..end];
    }

    /// <summary>The step's script, its run block without the YAML indent.</summary>
    private static string Script()
    {
        string step = Step();
        int run = step.IndexOf("run: |\n", StringComparison.Ordinal);
        Assert.True(run > 0, "the signing step should run a script");
        return string.Join("\n", step[(run + "run: |\n".Length)..].Split('\n')
            .TakeWhile(line => line.StartsWith("          ", StringComparison.Ordinal) || line.Length == 0)
            .Select(line => line.Length == 0 ? line : line[10..]));
    }

    /// <summary>Signing is turned on only in its own step, before Promote, only when the secret exists, and its failure stops nothing.</summary>
    [Fact]
    public void Signing_is_set_up_only_in_its_step_before_promote_and_only_when_the_key_exists()
    {
        string job = PromoteJob();
        string step = Step();
        Assert.Contains("HAS_COMMIT_SIGNING_KEY: ${{ secrets.COMMIT_SIGNING_KEY != '' }}", job, StringComparison.Ordinal);
        Assert.Contains("if: env.HAS_COMMIT_SIGNING_KEY == 'true'", step, StringComparison.Ordinal);
        Assert.Contains("continue-on-error: true", step, StringComparison.Ordinal);
        Assert.True(job.IndexOf("# #region signing", StringComparison.Ordinal) < job.IndexOf("- name: Promote", StringComparison.Ordinal), "signing is set up before Promote");
        foreach (string setting in new[] { "git config gpg.format ssh", "git config user.signingkey", "git config commit.gpgsign true" })
        {
            Assert.Equal(1, Gate().Split(setting).Length - 1);
            Assert.Contains(setting, step, StringComparison.Ordinal);
        }
        Assert.Contains("::warning::", step, StringComparison.Ordinal);
        // promote.sh signs through the job's configuration; it is not changed to ask for a signature itself.
        Assert.DoesNotContain(" -S", File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "promote.sh")), StringComparison.Ordinal);
    }

    /// <summary>The secret is read in env lines only, and no line of the step prints it or traces the shell.</summary>
    [Fact]
    public void The_key_is_named_only_in_env_and_never_printed()
    {
        string[] named = [.. Gate().Split('\n').Where(line => line.Contains("secrets.COMMIT_SIGNING_KEY", StringComparison.Ordinal)).Select(line => line.Trim())];
        Assert.Equal(["HAS_COMMIT_SIGNING_KEY: ${{ secrets.COMMIT_SIGNING_KEY != '' }}", "COMMIT_SIGNING_KEY: ${{ secrets.COMMIT_SIGNING_KEY }}"], named);
        string script = Script();
        Assert.DoesNotContain("set -x", script, StringComparison.Ordinal);
        foreach (string line in script.Split('\n').Where(line => line.Contains("$COMMIT_SIGNING_KEY", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain("echo", line, StringComparison.Ordinal);
            Assert.Contains("> \"$key\"", line, StringComparison.Ordinal);
        }
    }

    /// <summary>The step's own script with a good throwaway key: the amend promote.sh makes is signed.</summary>
    [Fact]
    public void A_good_key_signs_the_amend()
    {
        // ssh-keygen and git's ssh signing run on GitHub's Ubuntu runners and on Linux.
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        using var scratch = new Scratch();
        string key = scratch.Key();
        var (code, output) = scratch.RunStep(File.ReadAllText(key));
        Assert.True(code == 0, output);
        Assert.Contains("signing is on", output, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", output, StringComparison.Ordinal);
        scratch.Amend();
        File.WriteAllText(Path.Combine(scratch.Root, "allowed"), $"steve@example.com {File.ReadAllText(key + ".pub").Trim()}\n");
        Assert.Equal("G", scratch.Git($"-c gpg.ssh.allowedSignersFile={Path.Combine(scratch.Root, "allowed")} log -1 --format=%G?").Trim());
    }

    /// <summary>The step's own script with a key that will not sign: one warning, signing left off, and the amend still lands.</summary>
    [Fact]
    public void A_key_that_will_not_sign_leaves_the_version_unsigned_and_never_stops_it()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        using var scratch = new Scratch();
        var (code, output) = scratch.RunStep("not a key");
        Assert.True(code == 0, output);
        Assert.Contains("::warning::", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, scratch.Git("config --get commit.gpgsign").Trim());
        scratch.Amend();
        Assert.Equal("N", scratch.Git("log -1 --format=%G?").Trim());
    }

    /// <summary>A scratch repository with one commit, thrown away with the test (RULE 79: nothing permanent is touched).</summary>
    private sealed class Scratch : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("signing-").FullName;

        private string Repository => Path.Combine(Root, "repo");

        public Scratch()
        {
            Directory.CreateDirectory(Repository);
            Git("init -q");
            File.WriteAllText(Path.Combine(Repository, "f"), "a\n");
            Git("add f");
            Git("-c user.name=Steve -c user.email=steve@example.com commit -q -m one");
        }

        /// <summary>A throwaway ed25519 key with no passphrase; its path.</summary>
        public string Key()
        {
            string key = Path.Combine(Root, "key");
            Run("ssh-keygen", $"-q -t ed25519 -N \"\" -f \"{key}\"", Root, []);
            return key;
        }

        /// <summary>The step's script, as the runner runs it: the key in its env, a temp folder of its own.</summary>
        public (int Code, string Output) RunStep(string secret)
        {
            string file = Path.Combine(Root, "step.sh");
            File.WriteAllText(file, Script());
            return Run("bash", $"\"{file}\"", Repository, new() { ["COMMIT_SIGNING_KEY"] = secret, ["RUNNER_TEMP"] = Root });
        }

        /// <summary>promote.sh's amend: the committer is the author.</summary>
        public void Amend() => Git("-c user.name=Steve -c user.email=steve@example.com commit -q --amend --no-edit");

        public string Git(string arguments) => Run("git", arguments, Repository, []).Output;

        private static (int Code, string Output) Run(string file, string arguments, string folder, Dictionary<string, string> env)
        {
            var start = new ProcessStartInfo(file, arguments) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var (name, value) in env)
            {
                start.Environment[name] = value;
            }
            using var process = Process.Start(start)!;
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output);
        }

        public void Dispose() => Directory.Delete(Root, true);
    }
}
