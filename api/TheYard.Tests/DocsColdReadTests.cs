using System.Diagnostics;
using TheYard.Api.Features.Docs;
using Xunit.Abstractions;

namespace TheYard.Tests;

/// <summary>
/// The docs routes answer fast on their first call after a roll. The sidebar's marks (/api/docs/enforced) once read
/// ADR-075's table and the gate's megabyte of results once a record, a hundred and sixty times, and the roll's page
/// sweep gave up on the route at thirty seconds and turned the after-roll red; the Quality page read its history once a
/// live number. Now RuleBook reads the table and the results once for every record, and DataFiles parses a data file
/// once per write of it. The marks are timed cold on a copy of the records no other test has read; the budget is loose,
/// a quarter of what the old reading took on the same machine, so a shared runner does not fail it for its own reasons.
/// </summary>
public sealed class DocsColdReadTests(ITestOutputHelper output) : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"docs-cold-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void The_marks_first_call_reads_the_table_once_for_every_record_and_answers_inside_a_second_and_a_half()
    {
        // The records, the gate's results and the Function's test classes by name, as the build carries them.
        Directory.CreateDirectory(Path.Combine(root, "docs", "decisions"));
        Directory.CreateDirectory(Path.Combine(root, "data"));
        Directory.CreateDirectory(Path.Combine(root, "functions", "jobhunt.Tests"));
        foreach (string record in Directory.GetFiles(Path.Combine(Repo.Root(), "docs", "decisions"), "ADR-*.md"))
        {
            File.Copy(record, Path.Combine(root, "docs", "decisions", Path.GetFileName(record)));
        }
        File.Copy(Path.Combine(Repo.Root(), "data", "test-results.json"), Path.Combine(root, "data", "test-results.json"));
        foreach (string suite in Directory.GetFiles(Path.Combine(Repo.Root(), "functions", "jobhunt.Tests"), "*Tests.cs", SearchOption.AllDirectories))
        {
            File.WriteAllText(Path.Combine(root, "functions", "jobhunt.Tests", Path.GetFileName(suite)), "");
        }

        var timer = Stopwatch.StartNew();
        var marks = EnforcedBy.Marks(root);
        timer.Stop();
        output.WriteLine($"{marks.Count} records marked on the first call in {timer.ElapsedMilliseconds} ms");

        Assert.Equal(EnforcedBy.Marks(Repo.Root()), marks);
        Assert.True(timer.ElapsedMilliseconds < 1500, $"the marks' first call took {timer.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void The_table_read_once_draws_every_rule_with_its_result_and_finds_each_record_s_own()
    {
        var book = RuleBook.Read(Repo.Root());
        string[] lines = book.Table().Split('\n');
        Assert.Equal(book.Rows.Count + 2, lines.Length);
        Assert.All(book.Rows, cells => Assert.Contains(lines, line => line.StartsWith($"| {cells[0]} | {cells[1]} | {cells[2]} | ", StringComparison.Ordinal)));
        // ADR-075's own table cites it as "This record", and a number past the table's is cited by none.
        Assert.NotEmpty(book.Citing("The rules a change has to pass", 75));
        Assert.Empty(book.Citing("No such record", 9999));
    }

    [Fact]
    public void A_data_file_is_parsed_once_a_write_and_read_again_when_the_promote_writes_it()
    {
        Directory.CreateDirectory(Path.Combine(root, "data"));
        string path = Path.Combine(root, "data", "quality-history.json");
        File.WriteAllText(path, """{"n":1}""");
        var written = File.GetLastWriteTimeUtc(path);
        Assert.Equal(1, DataFiles.Root(root, "quality-history.json").GetProperty("n").GetInt32());

        // The same length at the same write time is the same write: the kept parse answers and the file is not read.
        File.WriteAllText(path, """{"n":2}""");
        File.SetLastWriteTimeUtc(path, written);
        Assert.Equal(1, DataFiles.Root(root, "quality-history.json").GetProperty("n").GetInt32());

        // A new write is a new read.
        File.SetLastWriteTimeUtc(path, written.AddSeconds(1));
        Assert.Equal(2, DataFiles.Root(root, "quality-history.json").GetProperty("n").GetInt32());

        // A file this build lacks throws as reading it would, so the page's note for a missing file still shows.
        Assert.ThrowsAny<IOException>(() => DataFiles.Root(root, "test-results.json"));
    }
}
