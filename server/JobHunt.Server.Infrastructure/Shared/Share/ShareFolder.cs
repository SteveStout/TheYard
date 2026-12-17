using System.Text;

namespace JobHunt.Server.Infrastructure.Shared.Share;

/// <summary>
/// The share through its rclone mount. A read retries, because the mount can answer an I/O error while it catches up
/// with a file the share has grown, and a second look usually clears it. A folder's listing retries the same way, because
/// the mount answers an I/O error for a folder while the share's name will not resolve, and one such listing used to stop
/// the whole morning. A write the mount answers with an I/O error (Errno 5) is tried once more, two seconds later, and a
/// second failure throws: one such error writing a spool file stopped a whole canary run, and the 06:00 run has no second
/// try of its own. Every write is held to the write policy first.
/// </summary>
public sealed class ShareFolder : IShare
{
    private static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>A share at a root, with any link in the root's path resolved.</summary>
    /// <param name="root">The mount, or a link to it.</param>
    public ShareFolder(string root)
    {
        Root = new DirectoryInfo(root).ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(root);
    }

    /// <inheritdoc/>
    public string Root { get; }

    /// <summary>The waits between a failed read or listing and the next try.</summary>
    public IReadOnlyList<TimeSpan> Waits { get; init; } = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(15)];

    /// <summary>A folder's files that match a pattern; a test stands in a mount that fails.</summary>
    public Func<string, string, IEnumerable<string>> FileNames { get; init; } = Directory.EnumerateFiles;

    /// <summary>A folder's folders that match a pattern; a test stands in a mount that fails.</summary>
    public Func<string, string, IEnumerable<string>> FolderNames { get; init; } = Directory.EnumerateDirectories;

    /// <summary>The wait before a write the mount answered with an I/O error is tried once more.</summary>
    public TimeSpan WriteWait { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Bytes onto a file in a mode; a test stands in a mount that fails.</summary>
    public Func<string, byte[], FileMode, CancellationToken, Task> Put { get; init; } = PutAsync;

    /// <inheritdoc/>
    public string Full(string relative) => relative.Length == 0 ? Root : Path.Combine(Root, relative.Replace('\\', '/'));

    /// <inheritdoc/>
    public async Task<string> ReadAsync(string relative, CancellationToken ct)
    {
        byte[] bytes = await RetryAsync(() => File.ReadAllBytesAsync(Full(relative), ct), ct);
        return Decode(bytes);
    }

    /// <inheritdoc/>
    public Task<string> TailAsync(string relative, int bytes, CancellationToken ct) =>
        RetryAsync(
            async () =>
            {
                await using var stream = new FileStream(Full(relative), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                stream.Seek(Math.Max(0, stream.Length - bytes), SeekOrigin.Begin);
                using var reader = new StreamReader(stream, Utf8);
                return await reader.ReadToEndAsync(ct);
            },
            ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ShareFile>> ListAsync(string folder, string pattern, CancellationToken ct)
    {
        string full = Full(folder);
        return RetryAsync(
            () => Task.FromResult<IReadOnlyList<ShareFile>>(Directory.Exists(full)
                ? [.. FileNames(full, pattern).Select(path => new ShareFile(Path.GetRelativePath(Root, path).Replace('\\', '/'), File.GetLastWriteTimeUtc(path)))]
                : []),
            ct);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> FoldersAsync(string folder, string pattern, CancellationToken ct)
    {
        string full = Full(folder);
        return RetryAsync(
            () => Task.FromResult<IReadOnlyList<string>>(Directory.Exists(full)
                ? [.. FolderNames(full, pattern).Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))]
                : []),
            ct);
    }

    /// <inheritdoc/>
    public Task<bool> ExistsAsync(string relative, CancellationToken ct) => Task.FromResult(File.Exists(Full(relative)));

    /// <inheritdoc/>
    public async Task WriteAsync(string relative, string text, CancellationToken ct)
    {
        string full = Allowed(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        byte[] bytes = Utf8.GetBytes(text);
        await OnceMoreAsync(() => Put(full, bytes, FileMode.Create, ct), () => Task.FromResult(false), ct);
    }

    /// <inheritdoc/>
    public async Task WriteNewAsync(string relative, string text, CancellationToken ct)
    {
        string full = Allowed(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await OnceMoreAsync(() => Put(full, Utf8.GetBytes(text), FileMode.CreateNew, ct), () => LandedNewAsync(relative, full, text, ct), ct);
        if (await ReadAsync(relative, ct) != text)
        {
            throw new IOException($"{relative} did not read back as written");
        }
    }

    /// <inheritdoc/>
    public async Task AppendAsync(string relative, string text, CancellationToken ct)
    {
        string full = Allowed(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        byte[] bytes = Utf8.GetBytes(text);
        long before = File.Exists(full) ? new FileInfo(full).Length : 0;
        await OnceMoreAsync(() => Put(full, bytes, FileMode.Append, ct), () => LandedAppendAsync(full, before, bytes, ct), ct);
    }

    /// <inheritdoc/>
    public async Task SetAsideAsync(string relative, string name, CancellationToken ct)
    {
        string from = Allowed(relative), to = Allowed($"{relative[..(relative.LastIndexOf('/') + 1)]}{name}");
        await OnceMoreAsync(
            () =>
            {
                File.Move(from, to, overwrite: false);
                return Task.CompletedTask;
            },
            () => Task.FromResult(File.Exists(to) && !File.Exists(from)),
            ct);
    }

    /// <inheritdoc/>
    public Task CopyInAsync(string from, string relative, CancellationToken ct)
    {
        string full = Allowed(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.Copy(from, full, overwrite: true);
        return Task.CompletedTask;
    }

    /// <summary>Writes bytes to a file opened in a mode: Create for a whole write, CreateNew for a spool file, Append.</summary>
    /// <param name="full">The file's full path.</param>
    /// <param name="bytes">What to write.</param>
    /// <param name="mode">How the file opens.</param>
    /// <param name="ct">Stops the write.</param>
    public static async Task PutAsync(string full, byte[] bytes, FileMode mode, CancellationToken ct)
    {
        await using var stream = new FileStream(full, mode, FileAccess.Write);
        await stream.WriteAsync(bytes, ct);
    }

    private static string Decode(byte[] bytes) =>
        bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? Utf8.GetString(bytes, 3, bytes.Length - 3) : Utf8.GetString(bytes);

    private string Allowed(string relative) =>
        WritePolicy.Allowed(relative) ? Full(relative) : throw new UnauthorizedAccessException($"{relative} is outside what this process may write");

    private static bool IsEio(IOException failure) =>
        failure.HResult == 5 || failure.Message.Contains("Input/output error", StringComparison.Ordinal);

    private async Task OnceMoreAsync(Func<Task> write, Func<Task<bool>> landed, CancellationToken ct)
    {
        try
        {
            await write();
            return;
        }
        catch (IOException failure) when (IsEio(failure))
        {
            await Task.Delay(WriteWait, ct);
        }
        if (!await landed())
        {
            await write();
        }
    }

    private async Task<bool> LandedNewAsync(string relative, string full, string text, CancellationToken ct)
    {
        if (!File.Exists(full))
        {
            return false;
        }
        string there = await ReadAsync(relative, ct);
        if (there == text)
        {
            return true;
        }
        if (!text.StartsWith(there, StringComparison.Ordinal))
        {
            throw new IOException($"{relative} holds text this write did not make after the mount's I/O error, so it is left as it is");
        }
        File.Delete(full);
        return false;
    }

    private static async Task<bool> LandedAppendAsync(string full, long before, byte[] bytes, CancellationToken ct)
    {
        if (!File.Exists(full) || new FileInfo(full).Length < before + bytes.Length)
        {
            return false;
        }
        await using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        stream.Seek(before, SeekOrigin.Begin);
        byte[] there = new byte[bytes.Length];
        await stream.ReadExactlyAsync(there, ct);
        return there.AsSpan().SequenceEqual(bytes);
    }

    private async Task<T> RetryAsync<T>(Func<Task<T>> read, CancellationToken ct)
    {
        foreach (TimeSpan wait in Waits)
        {
            try
            {
                return await read();
            }
            catch (IOException failure) when (failure is not FileNotFoundException and not DirectoryNotFoundException)
            {
                await Task.Delay(wait, ct);
            }
        }
        return await read();
    }
}
