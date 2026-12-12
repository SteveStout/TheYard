using Azure;
using Azure.Storage.Files.Shares;
using Azure.Storage.Files.Shares.Models;

namespace JobHunt.Infrastructure.Features.Merge;

/// <summary>
/// The merger's files on the Azure Files share, read and written over HTTPS with the same
/// connection the rest of this app uses. <paramref name="root"/> is a folder inside the share the
/// merger treats as its job-hunt folder: empty for the real folder, a scratch folder for a test.
/// A folder it has made sure of is remembered for an hour (<see cref="EnsuredFolders"/>), because the share
/// bills every create, including one that finds the folder already there.
/// </summary>
public sealed class ShareMergeStore(ShareClient share, string root, TimeProvider? clock = null) : IMergeStore
{
    private const int MaxRange = 4 * 1024 * 1024;

    private readonly EnsuredFolders _ensured = new(clock ?? TimeProvider.System);

    public async Task<bool> ExistsAsync(string path, CancellationToken ct) =>
        (await File(path).ExistsAsync(ct)).Value;

    public async Task<byte[]> ReadAsync(string path, CancellationToken ct)
    {
        var download = await File(path).DownloadAsync(cancellationToken: ct);
        using var buffer = new MemoryStream();
        await download.Value.Content.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    /// <inheritdoc />
    public async Task<byte[]> ReadFromAsync(string path, long offset, CancellationToken ct)
    {
        try
        {
            var download = await File(path).DownloadAsync(new ShareFileDownloadOptions { Range = new HttpRange(offset) }, ct);
            using var buffer = new MemoryStream();
            await download.Value.Content.CopyToAsync(buffer, ct);
            return buffer.ToArray();
        }
        catch (RequestFailedException ex) when (ex.Status == 416)
        {
            // The range starts at or past the end: nothing new.
            return [];
        }
    }

    public async Task<MergeEntry?> StatAsync(string path, CancellationToken ct)
    {
        try
        {
            // One properties request: the size and the times, no content.
            ShareFileProperties properties = (await File(path).GetPropertiesAsync(cancellationToken: ct)).Value;
            DateTimeOffset written = properties.SmbProperties?.FileLastWrittenOn ?? properties.LastModified;
            return new MergeEntry(path.Split('/')[^1], written, properties.ContentLength);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct)
    {
        var entries = new List<MergeEntry>();
        var options = new ShareDirectoryGetFilesAndDirectoriesOptions { Traits = ShareFileTraits.Timestamps };
        try
        {
            await foreach (ShareFileItem item in Folder(folder).GetFilesAndDirectoriesAsync(options, ct))
            {
                if (item.IsDirectory) { continue; }
                DateTimeOffset written = item.Properties?.LastWrittenOn ?? item.Properties?.LastModified ?? DateTimeOffset.MinValue;
                entries.Add(new MergeEntry(item.Name, written, item.FileSize ?? 0));
            }
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return [];
        }
        return entries;
    }

    public async Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct)
    {
        var names = new List<string>();
        try
        {
            await foreach (ShareFileItem item in Folder(folder).GetFilesAndDirectoriesAsync(cancellationToken: ct))
            {
                if (item.IsDirectory) { names.Add(item.Name); }
            }
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return [];
        }
        return names;
    }

    public async Task EnsureFolderAsync(string folder, CancellationToken ct)
    {
        string path = string.Empty;
        foreach (string part in Full(folder).Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            path = path.Length == 0 ? part : $"{path}/{part}";
            if (!_ensured.Needs(path))
            {
                continue;
            }
            try
            {
                await share.GetDirectoryClient(path).CreateIfNotExistsAsync(cancellationToken: ct);
            }
            catch
            {
                _ensured.Forget(path);
                throw;
            }
            _ensured.Seen(path);
        }
    }

    public async Task WriteAsync(string path, byte[] bytes, CancellationToken ct)
    {
        ShareFileClient file = File(path);
        await file.CreateAsync(bytes.Length, cancellationToken: ct);
        await UploadAsync(file, bytes, 0, ct);
    }

    public async Task ReplaceAsync(string tempPath, string path, CancellationToken ct) =>
        await File(tempPath).RenameAsync(Full(path), new ShareFileRenameOptions { ReplaceIfExists = true }, cancellationToken: ct);

    public async Task MoveAsync(string path, string destination, CancellationToken ct) =>
        await File(path).RenameAsync(Full(destination), new ShareFileRenameOptions { ReplaceIfExists = false }, cancellationToken: ct);

    public async Task AppendAsync(string path, byte[] bytes, CancellationToken ct)
    {
        ShareFileClient file = File(path);
        long start = 0;
        if ((await file.ExistsAsync(ct)).Value)
        {
            ShareFileProperties properties = (await file.GetPropertiesAsync(cancellationToken: ct)).Value;
            start = properties.ContentLength;
            await file.SetHttpHeadersAsync(new ShareFileSetHttpHeadersOptions { NewSize = start + bytes.Length, HttpHeaders = Unhashed(properties) }, cancellationToken: ct);
        }
        else
        {
            await file.CreateAsync(bytes.Length, cancellationToken: ct);
        }
        await UploadAsync(file, bytes, start, ct);
    }

    /// <summary>
    /// The content headers a resize carries: the file's own, and no hash. A resize that names only the size leaves the
    /// stored Content-MD5 as it was, the hash of the shorter file, and a reader that checks it refuses the whole file;
    /// naming the content headers makes the service set them together, so the hash is cleared. A content type is always
    /// named, the service's default when none is stored, because with none of them named the hash would stay.
    /// </summary>
    private static ShareFileHttpHeaders Unhashed(ShareFileProperties properties) => new()
    {
        ContentType = string.IsNullOrEmpty(properties.ContentType) ? "application/octet-stream" : properties.ContentType,
        ContentEncoding = properties.ContentEncoding?.ToArray(),
        ContentLanguage = properties.ContentLanguage?.ToArray(),
        ContentDisposition = properties.ContentDisposition,
        CacheControl = properties.CacheControl,
    };

    private static async Task UploadAsync(ShareFileClient file, byte[] bytes, long offset, CancellationToken ct)
    {
        for (int done = 0; done < bytes.Length; done += MaxRange)
        {
            int length = Math.Min(MaxRange, bytes.Length - done);
            using var chunk = new MemoryStream(bytes, done, length, writable: false);
            await file.UploadRangeAsync(new HttpRange(offset + done, length), chunk, cancellationToken: ct);
        }
    }

    private string Full(string path) =>
        string.IsNullOrEmpty(root) ? path.Trim('/') : $"{root.Trim('/')}/{path.Trim('/')}";

    private ShareDirectoryClient Folder(string folder)
    {
        string full = Full(folder);
        return full.Length == 0 ? share.GetRootDirectoryClient() : share.GetDirectoryClient(full);
    }

    private ShareFileClient File(string path)
    {
        string full = Full(path);
        int slash = full.LastIndexOf('/');
        ShareDirectoryClient folder = slash < 0 ? share.GetRootDirectoryClient() : share.GetDirectoryClient(full[..slash]);
        return folder.GetFileClient(full[(slash + 1)..]);
    }
}
