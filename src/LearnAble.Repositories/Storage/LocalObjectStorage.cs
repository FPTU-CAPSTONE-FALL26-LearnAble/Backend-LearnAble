using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;

public sealed class LocalStorageSettings
{
    public string RootPath { get; set; } = "storage-local";
}

/// <summary>
/// Development/test replacement for S3 that keeps objects under {RootPath}/{bucket}/{key}.
/// Read URLs are file:// URIs: they work for inspection on the host machine, not for remote browsers.
/// </summary>
public sealed class LocalObjectStorage : IAudioObjectStorage, IMaterialObjectStorage, IExamObjectStorage
{
    private readonly string _root;
    private readonly ILogger<LocalObjectStorage> _logger;

    public LocalObjectStorage(IOptions<LocalStorageSettings> settings, ILogger<LocalObjectStorage> logger)
    {
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(settings.Value.RootPath) ? "storage-local" : settings.Value.RootPath);
        _logger = logger;
    }

    public Task UploadAsync(string bucket, string key, Stream data, CancellationToken ct)
    {
        return UploadAsync(bucket, key, data, "application/octet-stream", ct);
    }

    public async Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct)
    {
        var path = Resolve(bucket, key);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Write to a temporary file first so readers never observe a partially written object.
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                await data.CopyToAsync(file, ct);
            }

            File.Move(temporary, path, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Unavailable(exception);
        }
    }

    public Task CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var source = Resolve(sourceBucket, sourceKey);
        var target = Resolve(bucket, key);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, true);
            return Task.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Unavailable(exception);
        }
    }

    public Task DeleteAsync(string bucket, string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            // Like S3 DeleteObject, deleting a missing key succeeds.
            File.Delete(Resolve(bucket, key));
            return Task.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Unavailable(exception);
        }
    }

    public Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(File.Exists(Resolve(bucket, key)));
    }

    public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new Uri(Resolve(bucket, key)).AbsoluteUri);
    }

    public async Task<byte[]> ReadDocumentAsync(string bucket, string key, CancellationToken ct)
    {
        try
        {
            await using var file = File.OpenRead(Resolve(bucket, key));
            const int max = 20 * 1024 * 1024;
            if (file.Length is <= 0 or > max) { throw new FileStorageException(); }
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = await file.ReadAsync(buffer, ct)) > 0)
            {
                if (output.Length + count > max) { throw new FileStorageException(); }
                await output.WriteAsync(buffer.AsMemory(0, count), ct);
            }
            return output.ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Unavailable(exception);
        }
    }

    private string Resolve(string bucket, string key)
    {
        if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(key))
        {
            throw new FileStorageException();
        }

        var segments = new[] { bucket }.Concat(key.Split('/', StringSplitOptions.RemoveEmptyEntries)).ToList();
        if (segments.Any(segment => segment is "." or ".." || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new FileStorageException();
        }

        var path = Path.GetFullPath(Path.Combine(new[] { _root }.Concat(segments).ToArray()));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new FileStorageException();
        }

        return path;
    }

    private FileStorageException Unavailable(Exception exception)
    {
        _logger.LogWarning("Local storage operation failed ({ErrorType}).", exception.GetType().Name);
        return new FileStorageException();
    }
}
