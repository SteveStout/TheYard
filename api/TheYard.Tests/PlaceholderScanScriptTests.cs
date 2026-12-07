using System.Diagnostics;

namespace TheYard.Tests;

/// <summary>
/// <c>scripts/check_placeholders.sh</c> run for real in a throwaway repository, as the preflight runs it. The cop's fill
/// numbers every whole placeholder in the tree, so one in a code comment is green until the landing and red after it
/// (the history rule); the scan refuses it under api/, server/, functions/, src/ and scripts/ and reads nothing in docs/.
///
/// <para>The placeholders are spelled in two parts here, as the script spells them, because the fill replaces every
/// whole one in the tree, this file's included.</para>
/// </summary>
public sealed class PlaceholderScanScriptTests : IDisposable
{
    private static readonly string Ver = "@" + "VER@";
    private static readonly string Day = "@" + "DATE@";
    private static readonly string Adr = "@" + "ADR@";

    private readonly string _work = Path.Combine(Path.GetTempPath(), "placeholders-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(_work, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            Directory.Delete(_work, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is the system's to clear.
        }
    }

    // #region the-sandbox
    private static (int Code, string Output) Run(string dir, string file, string args)
    {
        var start = new ProcessStartInfo(file, args) { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["GIT_AUTHOR_NAME"] = start.Environment["GIT_COMMITTER_NAME"] = "Gate Test";
        start.Environment["GIT_AUTHOR_EMAIL"] = start.Environment["GIT_COMMITTER_EMAIL"] = "gate@example.com";
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + errors.GetAwaiter().GetResult());
    }

    /// <summary>A repository with the scan in it and the given files committed; the scan's answer.</summary>
    private (int Code, string Output) Scan(params (string Path, string Text)[] files)
    {
        Directory.CreateDirectory(Path.Combine(_work, "scripts"));
        File.Copy(Path.Combine(Repo.Root(), "scripts", "check_placeholders.sh"), Path.Combine(_work, "scripts", "check_placeholders.sh"));
        foreach (var (path, text) in files)
        {
            string full = Path.Combine(_work, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }
        Assert.Equal(0, Run(_work, "git", "init -q -b main").Code);
        Assert.Equal(0, Run(_work, "git", "add -A").Code);
        Assert.Equal(0, Run(_work, "git", "commit -q -m one").Code);
        return Run(_work, "bash", "scripts/check_placeholders.sh");
    }
    // #endregion the-sandbox

    // #region the-cases
    /// <summary>The failure of 1.0.5.123: a comment naming the addendum by its version, refused with its file, its line and the way to write it.</summary>
    [Fact]
    public void A_placeholder_in_an_api_comment_is_refused_by_file_and_line()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        var (code, output) = Scan(("api/TheYard.Api/Features/Docs/Endpoints.cs", $"// A line.\n// (ADR-029, the addendum of {Ver})\nclass X {{ }}\n"));

        Assert.Equal(1, code);
        Assert.Contains("api/TheYard.Api/Features/Docs/Endpoints.cs:2:", output, StringComparison.Ordinal);
        Assert.Contains("name the addendum by its title; a code comment never carries a version", output, StringComparison.Ordinal);
    }

    /// <summary>The records, the changelog and the message are where a placeholder lives, and none of them is read.</summary>
    [Fact]
    public void A_placeholder_in_docs_passes()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        var (code, output) = Scan(
            ("docs/CHANGELOG.md", $"- **{Ver}** ({Day}): a line, with ADR-{Adr}.\n"),
            ("docs/decisions/ADR-001-one.md", $"# ADR: one\n\n## Addendum, {Day} ({Ver})\n"),
            ("api/TheYard.Api/Program.cs", "// Nothing here.\n"));

        Assert.True(code == 0, output);
    }

    /// <summary>A file that handles the placeholders spells each in two parts, so it holds none whole and the scan has nothing to exempt.</summary>
    [Fact]
    public void A_placeholder_spelled_in_two_parts_passes()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        var (code, output) = Scan(
            ("scripts/fill.sh", "mark=\"@\"\"VER@\"\n"),
            ("api/TheYard.Tests/FillTests.cs", "static readonly string Day = \"@\" + \"DATE@\";\n"));

        Assert.True(code == 0, output);
    }

    /// <summary>
    /// A new record names its number in the catalogue's line and the menu's entry, which the fill numbers as it numbers
    /// the record's file; the record mark there passes, and a version or a date there, or the record mark in any other
    /// file, is still refused.
    /// </summary>
    [Fact]
    public void A_new_records_number_in_the_catalogue_and_the_menu_passes_and_nothing_else_does()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        const string Catalog = "api/TheYard.Api/Shared/Documentation/DocumentationCatalog.cs";
        const string Menu = "src/library/decisionRecords/records151to180.ts";
        var (code, output) = Scan(
            (Catalog, $"        [\"adr-one\"] = \"docs/decisions/ADR-{Adr}-one.md\",\n"),
            (Menu, $"    number: '{Adr}',\n"));
        Assert.True(code == 0, output);

        Directory.Delete(_work, recursive: true);
        (code, output) = Scan(
            (Catalog, $"        [\"adr-one\"] = \"docs/decisions/ADR-{Adr}-one.md\",\n"),
            (Menu, $"    number: '{Adr}',\n    // the addendum of {Ver}\n"),
            ("src/library/decisionRecords/records.ts", $"    number: '{Adr}',\n"));
        Assert.Equal(1, code);
        Assert.Contains(Menu + ":2:", output, StringComparison.Ordinal);
        Assert.Contains("src/library/decisionRecords/records.ts:1:", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Catalog, output, StringComparison.Ordinal);
        Assert.DoesNotContain(Menu + ":1:", output, StringComparison.Ordinal);
    }

    /// <summary>Each of the five folders, and each of the three placeholders, is read.</summary>
    [Theory]
    [InlineData("server/Host/Program.cs", "ver")]
    [InlineData("functions/Jobs/Run.cs", "day")]
    [InlineData("src/lib/format.ts", "adr")]
    [InlineData("scripts/ship.sh", "ver")]
    public void Every_code_folder_and_every_placeholder_is_read(string path, string which)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        string mark = which switch { "ver" => Ver, "day" => Day, _ => Adr };
        var (code, output) = Scan((path, $"// see {mark}\n"));

        Assert.Equal(1, code);
        Assert.Contains(path + ":1:", output, StringComparison.Ordinal);
    }

    /// <summary>The preflight runs the scan, so the refusal reaches a lane before the push.</summary>
    [Fact]
    public void The_preflight_runs_the_scan()
    {
        string preflight = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "preflight.sh"));

        Assert.Contains("check placeholders bash scripts/check_placeholders.sh", preflight, StringComparison.Ordinal);
    }
    // #endregion the-cases
}
