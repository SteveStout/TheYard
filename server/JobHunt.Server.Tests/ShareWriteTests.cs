using JobHunt.Server.Infrastructure.Shared.Share;

namespace JobHunt.Server.Tests;

/// <summary>
/// A write the mount answers with an I/O error (Errno 5) is tried once more, never in a loop: one such error writing a spool file
/// stopped a canary run, and the 06:00 run has no second try of its own. A temp folder stands in
/// for the share and a stand-in write fails the way the mount does.
/// </summary>
public sealed class ShareWriteTests : IDisposable
{
    private const string Spool = "inbox/append-inbox/state.md/20261203-111619Z-server6am-close.md";

    private const string Runs = "nightly/server6am-runs.tsv";

    private readonly string folder = Directory.CreateTempSubdirectory("sharewrite-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private static IOException Eio(string full) => new($"Input/output error : '{full}'", 5);

    private ShareFolder FailingFirst(Func<int, string, byte[], FileMode, Task> first, Action<int>? counted = null)
    {
        int tries = 0;
        return new ShareFolder(folder)
        {
            WriteWait = TimeSpan.Zero,
            Put = async (full, bytes, mode, ct) =>
            {
                tries++;
                counted?.Invoke(tries);
                if (tries == 1)
                {
                    await first(tries, full, bytes, mode);
                    return;
                }
                await ShareFolder.PutAsync(full, bytes, mode, ct);
            },
        };
    }

    [Fact]
    public async Task A_spool_file_whose_first_write_meets_eio_is_written_on_the_second_try()
    {
        int tries = 0;
        var share = FailingFirst((_, full, _, _) => throw Eio(full), n => tries = n);
        await share.WriteNewAsync(Spool, "## LANE: server6am CLOSED\n", default);
        Assert.Equal("## LANE: server6am CLOSED\n", await share.ReadAsync(Spool, default));
        Assert.Equal(2, tries);
    }

    [Fact]
    public async Task A_whole_write_and_an_append_that_meet_eio_once_land_once()
    {
        var write = FailingFirst((_, full, _, _) => throw Eio(full));
        await write.WriteAsync("nightly/2026-12-03/0600.lock", "1\t2\n", default);
        Assert.Equal("1\t2\n", await write.ReadAsync("nightly/2026-12-03/0600.lock", default));

        await File.WriteAllTextAsync(Path.Combine(folder, Runs), "| a |\n");
        var append = FailingFirst((_, full, _, _) => throw Eio(full));
        await append.AppendAsync(Runs, "| b |\n", default);
        Assert.Equal("| a |\n| b |\n", await append.ReadAsync(Runs, default));
    }

    [Fact]
    public async Task An_append_that_landed_before_the_mount_answered_eio_is_not_written_twice()
    {
        Directory.CreateDirectory(Path.Combine(folder, "nightly"));
        await File.WriteAllTextAsync(Path.Combine(folder, Runs), "| a |\n");
        var share = FailingFirst(async (_, full, bytes, mode) =>
        {
            await ShareFolder.PutAsync(full, bytes, mode, default);
            throw Eio(full);
        });
        await share.AppendAsync(Runs, "| b |\n", default);
        Assert.Equal("| a |\n| b |\n", await share.ReadAsync(Runs, default));
    }

    [Fact]
    public async Task A_second_eio_throws_after_two_tries()
    {
        int tries = 0;
        var share = new ShareFolder(folder)
        {
            WriteWait = TimeSpan.Zero,
            Put = (full, _, _, _) =>
            {
                tries++;
                throw Eio(full);
            },
        };
        await Assert.ThrowsAsync<IOException>(() => share.WriteNewAsync(Spool, "x", default));
        Assert.Equal(2, tries);
        tries = 0;
        await Assert.ThrowsAsync<IOException>(() => share.AppendAsync(Runs, "x", default));
        Assert.Equal(2, tries);
    }

    [Fact]
    public async Task A_half_written_spool_file_ends_with_exactly_the_text()
    {
        const string Text = "## LANE: server6am CLOSED 06:59 CST Thu 12/3 | CLOSED |\n";
        var share = FailingFirst(async (_, full, bytes, mode) =>
        {
            await ShareFolder.PutAsync(full, bytes[..10], mode, default);
            throw Eio(full);
        });
        await share.WriteNewAsync(Spool, Text, default);
        Assert.Equal(Text, await share.ReadAsync(Spool, default));
    }

    [Fact]
    public async Task A_spool_file_that_landed_whole_before_the_eio_is_kept_as_it_is()
    {
        int tries = 0;
        var share = FailingFirst(
            async (_, full, bytes, mode) =>
            {
                await ShareFolder.PutAsync(full, bytes, mode, default);
                throw Eio(full);
            },
            n => tries = n);
        await share.WriteNewAsync(Spool, "whole\n", default);
        Assert.Equal("whole\n", await share.ReadAsync(Spool, default));
        Assert.Equal(1, tries);
    }

    [Fact]
    public async Task Another_writer_s_file_after_an_eio_is_never_deleted()
    {
        var share = FailingFirst(async (_, full, _, _) =>
        {
            await File.WriteAllTextAsync(full, "another lane's lock\n");
            throw Eio(full);
        });
        await Assert.ThrowsAsync<IOException>(() => share.WriteNewAsync("nightly/2026-12-03/0600.lock", "mine\n", default));
        Assert.Equal("another lane's lock\n", await share.ReadAsync("nightly/2026-12-03/0600.lock", default));
    }

    [Fact]
    public async Task An_error_that_is_not_eio_is_not_tried_again()
    {
        int tries = 0;
        var share = new ShareFolder(folder)
        {
            WriteWait = TimeSpan.Zero,
            Put = (full, _, _, _) =>
            {
                tries++;
                throw new IOException($"No space left on device : '{full}'", 28);
            },
        };
        await Assert.ThrowsAsync<IOException>(() => share.WriteAsync(Runs, "x", default));
        Assert.Equal(1, tries);
    }
}
