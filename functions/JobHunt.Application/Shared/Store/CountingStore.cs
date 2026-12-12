namespace JobHunt.Application.Shared.Store;

/// <summary>
/// The job-hunt folder with every call counted, so a pass can say on its run line how many times it asked the share
/// (share_calls). Why: the share is billed and throttled per call, and a pass that asks it once for every file it has
/// ever written grows its calls without anyone seeing it; a number on every run line makes that growth visible.
/// </summary>
/// <param name="inner">The store the calls go to.</param>
public sealed class CountingStore(IMergeStore inner) : IMergeStore
{
    private int calls;

    /// <summary>The calls made through this store so far.</summary>
    public int Calls => calls;

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string path, CancellationToken ct) => Count(inner.ExistsAsync(path, ct));

    /// <inheritdoc />
    public Task<byte[]> ReadAsync(string path, CancellationToken ct) => Count(inner.ReadAsync(path, ct));

    /// <inheritdoc />
    public Task<byte[]> ReadFromAsync(string path, long offset, CancellationToken ct) => Count(inner.ReadFromAsync(path, offset, ct));

    /// <inheritdoc />
    public Task<MergeEntry?> StatAsync(string path, CancellationToken ct) => Count(inner.StatAsync(path, ct));

    /// <inheritdoc />
    public Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct) => Count(inner.ListFilesAsync(folder, ct));

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct) => Count(inner.ListFoldersAsync(folder, ct));

    /// <inheritdoc />
    public Task EnsureFolderAsync(string folder, CancellationToken ct) => Count(inner.EnsureFolderAsync(folder, ct));

    /// <inheritdoc />
    public Task WriteAsync(string path, byte[] bytes, CancellationToken ct) => Count(inner.WriteAsync(path, bytes, ct));

    /// <inheritdoc />
    public Task ReplaceAsync(string tempPath, string path, CancellationToken ct) => Count(inner.ReplaceAsync(tempPath, path, ct));

    /// <inheritdoc />
    public Task MoveAsync(string path, string destination, CancellationToken ct) => Count(inner.MoveAsync(path, destination, ct));

    /// <inheritdoc />
    public Task AppendAsync(string path, byte[] bytes, CancellationToken ct) => Count(inner.AppendAsync(path, bytes, ct));

    private T Count<T>(T call)
    {
        Interlocked.Increment(ref calls);
        return call;
    }
}
