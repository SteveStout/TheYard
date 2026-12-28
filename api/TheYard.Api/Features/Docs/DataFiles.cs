// The JSON files under data/ that the documents' live numbers read, parsed once a write of the file and kept, so a page
// that asks one file for seventy numbers reads it once.
using System.Text.Json;

namespace TheYard.Api.Features.Docs;

// #region data-files
/// <summary>
/// The quality history and the gate's results, each parsed once per write of its file. The Quality page asks the
/// history for every one of its live numbers, and every decision record asks the results for its "Enforced by"
/// section, so a file read per number made the page's first read, and the roll's sweep over every record, read the
/// same megabyte over and over. An answer is kept against the file's write time and length, the way QualityTrendFence
/// keeps its readings, so the promote's next write is read fresh, and the cache is bounded and expires like every other.
/// </summary>
public static class DataFiles
{
    /// <summary>The parsed files, a handful at most, about twice each file's size apiece.</summary>
    private static readonly BoundedCache<string, Parsed> Kept =
        new(8, 64L << 20, TimeSpan.FromMinutes(30), parsed => parsed.Bytes, comparer: StringComparer.Ordinal);

    /// <summary>
    /// The root of data/<paramref name="name"/> under <paramref name="repoRoot"/>, from the parse of the file as it is
    /// written now. A file this build lacks throws as reading it would, so every reader's note for a missing file stands.
    /// </summary>
    public static JsonElement Root(string repoRoot, string name)
    {
        var file = new FileInfo(Path.Combine(repoRoot, "data", name));
        string key = $"{file.FullName}|{file.LastWriteTimeUtc.Ticks}|{file.Length}";
        if (Kept.TryGet(key, out var kept))
        {
            return kept.Root;
        }
        using var document = JsonDocument.Parse(File.ReadAllText(file.FullName));
        var parsed = new Parsed(document.RootElement.Clone(), file.Length * 2);
        Kept.Set(key, parsed);
        return parsed.Root;
    }

    /// <summary>One file's parse, detached from its document so it outlives the read, and its size as the cache counts it.</summary>
    /// <param name="Root">The file's root element.</param>
    /// <param name="Bytes">About what it holds in memory.</param>
    private sealed record Parsed(JsonElement Root, long Bytes);
}
// #endregion data-files
