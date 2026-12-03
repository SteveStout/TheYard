namespace TheYard.Tests;

/// <summary>
/// PersistenceTests weighs the database and its write-ahead log, and SQLite may checkpoint and
/// delete the -wal file between a look and a read. That race turned a gate red on a commit that
/// passed unchanged when pushed again, so it is held here with the deletion put in the gap on purpose.
/// The files are throwaway ones in the temp folder, born and removed with the test.
/// </summary>
public class BytesOnDiskTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"theyard-bytes-{Guid.NewGuid():N}.db");

    private string Wal => _file + "-wal";

    [Fact]
    public void A_log_deleted_after_it_was_seen_and_before_its_size_is_read_counts_as_nothing()
    {
        File.WriteAllBytes(Wal, new byte[4096]);

        long bytes = BytesOnDisk.Of([Wal], beforeRead: File.Delete);

        Assert.Equal(0, bytes);
    }

    [Fact]
    public void The_files_that_are_there_are_summed_and_a_missing_one_adds_nothing()
    {
        File.WriteAllBytes(_file, new byte[3000]);
        File.WriteAllBytes(Wal, new byte[1000]);

        Assert.Equal(4000, BytesOnDisk.Of([_file, Wal, _file + "-shm"]));
    }

    public void Dispose()
    {
        foreach (string leftover in new[] { _file, Wal })
        {
            File.Delete(leftover);
        }
        GC.SuppressFinalize(this);
    }
}
