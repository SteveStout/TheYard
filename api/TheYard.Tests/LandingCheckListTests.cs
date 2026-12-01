using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The landing check's two lists held to the code (ADR-098, the addendum of 1.0.5.233): scripts/landing_check.sh runs the
/// xUnit classes in its-readers region on the commit promote.sh has folded the results into, and names in its left-out
/// region each class that only names a folded path, with the reason. A class added later that reads a folded file
/// would otherwise sit outside the check unseen, so this fails when a test file names a folded path, or walks the
/// tree for a kind that covers one, and its class is in neither list; when a listed reader is not a class in this
/// assembly with a test; when a left-out name matches no class in the test tree; and when a folded file has no reader.
///
/// <para>It cannot see a reader that reaches a folded file only through the host, without naming it. The record says
/// so, and CI on main is the backstop for that one.</para>
/// </summary>
public sealed class LandingCheckListTests
{
    private static readonly string Tests = Path.Combine(Repo.Root(), "api", "TheYard.Tests");

    private static string Script(string name) => File.ReadAllText(Path.Combine(Repo.Root(), "scripts", name)).ReplaceLineEndings("\n");

    // #region the-lists
    /// <summary>The files promote.sh folds into the commit: its allow-list, the one place they are named together.</summary>
    private static List<string> Folded()
    {
        Match list = Regex.Match(Script("promote.sh"), @"grep -vxE '([^']+)'");
        Assert.True(list.Success, "promote.sh should name the files it folds in one grep -vxE allow-list");
        return [.. list.Groups[1].Value.Split('|').Select(path => path.Replace("\\.", ".", StringComparison.Ordinal))];
    }

    private static string Region(string name)
    {
        string script = Script("landing_check.sh");
        int start = script.IndexOf($"# #region {name}\n", StringComparison.Ordinal);
        int end = script.IndexOf($"# #endregion {name}\n", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, $"landing_check.sh should hold the region {name}");
        return script[start..end];
    }

    /// <summary>Each reader, one a line in the readers array, with the folded files its comment says it reads.</summary>
    private static Dictionary<string, string> Readers() =>
        Regex.Matches(Region("the-readers"), @"^  ([A-Za-z]\w*) # (.+)$", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);

    /// <summary>Each class left out, one a comment line, with its reason.</summary>
    private static Dictionary<string, string> LeftOut() =>
        Regex.Matches(Region("left-out"), @"^#   ([A-Za-z]\w*): (.+)$", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
    // #endregion the-lists

    // #region the-test-tree
    /// <summary>
    /// Every C# file of the test tree but this one, with its class: the file's name up to its first dot, the way the
    /// tree names them, so a partial file (PromoteScriptTests.Landing.cs) counts as its class.
    /// </summary>
    private static IEnumerable<(string File, string Class, string Text)> TestFiles() =>
        Directory.EnumerateFiles(Tests, "*.cs", SearchOption.TopDirectoryOnly)
            .Where(path => Path.GetFileName(path) != "LandingCheckListTests.cs")
            .Select(path => (Path.GetFileName(path), Path.GetFileName(path).Split('.')[0], File.ReadAllText(path)));

    /// <summary>
    /// Whether a file could read a folded file: it names one by its file name, or it walks the repository with
    /// Repo.FilesWith and holds one of the kinds the folded files are.
    /// </summary>
    private static bool Touches(string text, IReadOnlyList<string> folded) =>
        folded.Any(path => text.Contains(Path.GetFileName(path), StringComparison.Ordinal))
        || (text.Contains("Repo.FilesWith(", StringComparison.Ordinal)
            && folded.Select(path => $"\"{Path.GetExtension(path)}\"").Distinct().Any(kind => text.Contains(kind, StringComparison.Ordinal)));
    // #endregion the-test-tree

    [Fact]
    public void Every_test_file_that_names_a_folded_file_or_walks_for_its_kind_is_in_one_list()
    {
        var folded = Folded();
        Assert.Equal(8, folded.Count);
        var readers = Readers();
        var leftOut = LeftOut();
        var unlisted = TestFiles()
            .Where(file => Touches(file.Text, folded))
            .Where(file => !readers.ContainsKey(file.Class) && !leftOut.ContainsKey(file.Class))
            .Select(file => $"{file.Class} ({file.File})")
            .Distinct()
            .ToList();
        Assert.True(unlisted.Count == 0, "add each to landing_check.sh's readers, or to its left-out list with the reason: " + string.Join(", ", unlisted));
        Assert.Empty(readers.Keys.Intersect(leftOut.Keys));
    }

    [Fact]
    public void Every_listed_reader_is_a_class_with_tests_and_every_left_out_name_is_a_class_in_the_tree()
    {
        var withTests = typeof(LandingCheckListTests).Assembly.GetTypes()
            .Where(type => type.GetMethods().Any(method => method.GetCustomAttributes(typeof(FactAttribute), inherit: true).Length > 0))
            .Select(type => type.Name)
            .ToHashSet(StringComparer.Ordinal);
        var declared = TestFiles().Select(file => file.Class).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(Readers());
        var notTests = Readers().Keys.Where(name => !withTests.Contains(name)).ToList();
        Assert.True(notTests.Count == 0, "readers that are not a class with a test in this assembly: " + string.Join(", ", notTests));
        Assert.NotEmpty(LeftOut());
        var noFile = LeftOut().Keys.Where(name => !declared.Contains(name)).ToList();
        Assert.True(noFile.Count == 0, "left-out names that match no file in the test tree: " + string.Join(", ", noFile));
        Assert.Empty(LeftOut().Where(row => row.Value.Trim().Length < 10).Select(row => row.Key));
    }

    [Fact]
    public void Every_folded_file_has_a_listed_reader()
    {
        var says = Readers().Values.ToList();
        var unread = Folded().Where(path => !says.Any(reads => reads.Contains(Path.GetFileName(path), StringComparison.Ordinal))).ToList();
        Assert.True(unread.Count == 0, "no reader in landing_check.sh says it reads: " + string.Join(", ", unread));
    }
}
