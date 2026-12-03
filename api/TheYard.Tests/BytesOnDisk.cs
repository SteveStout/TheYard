namespace TheYard.Tests;

/// <summary>
/// The bytes a set of files holds on disk, where a file that is not there holds none.
/// SQLite checkpoints its write-ahead log into the database and deletes the -wal file
/// when it likes, so a file seen a moment ago can be gone by the time its size is read.
/// </summary>
internal static class BytesOnDisk
{
    /// <summary>The sum of the files' sizes, each read once.</summary>
    /// <param name="paths">The files, any of which may be missing.</param>
    /// <param name="beforeRead">Runs just before each size is read; the race's seam, a no-op outside its test.</param>
    public static long Of(IEnumerable<string> paths, Action<string>? beforeRead = null) =>
        paths.Sum(path =>
        {
            beforeRead?.Invoke(path);
            return SizeOf(path);
        });

    /// <summary>
    /// One read, no look first: a look and a read are two moments and the file can go between
    /// them, so a file that is missing when its size is asked for weighs nothing.
    /// </summary>
    private static long SizeOf(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (FileNotFoundException)
        {
            return 0;
        }
    }
}
