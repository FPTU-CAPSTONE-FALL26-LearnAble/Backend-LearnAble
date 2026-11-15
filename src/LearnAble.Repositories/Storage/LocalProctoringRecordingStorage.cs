using System.Security.Cryptography;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;

public sealed class LocalProctoringRecordingStorage : IProctoringRecordingStorage
{
    private readonly string _root;
    public bool IsLocal => true;

    public LocalProctoringRecordingStorage(IOptions<ProctoringStorageSettings> settings)
    {
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(settings.Value.LocalRootPath) ? "storage-local" : settings.Value.LocalRootPath);
    }

    private string Resolve(ProctoringStoredObject source)
    {
        var relative = source.Bucket + "/" + source.Key;
        if (relative.Contains('\\') || relative.Split('/').Any(part => part is "" or "." or ".."))
        {
            throw new FileStorageException();
        }
        var path = Path.GetFullPath(Path.Combine(_root, relative));
        if (!path.StartsWith(_root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new FileStorageException();
        }
        return path;
    }

    public Task<ProctoringUploadTicket> CreateUploadTicketAsync(ProctoringStoredObject target, long sizeBytes, string sha256,
        DateTimeOffset expiresAt, string localUploadPath, CancellationToken cancellationToken)
    {
        return Task.FromResult(new ProctoringUploadTicket(localUploadPath, "PUT",
            new Dictionary<string, string> { ["Content-Type"] = "video/mp4" }, true));
    }

    public async Task UploadLocalAsync(ProctoringStoredObject target, Stream input, long expectedSize, string sha256, CancellationToken cancellationToken)
    {
        var path = Resolve(target);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                long total = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, cancellationToken)) != 0)
                {
                    total += count;
                    if (total > expectedSize)
                    {
                        throw new FileStorageException();
                    }
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                }
                if (total != expectedSize || !string.Equals(Convert.ToHexString(hash.GetHashAndReset()), sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new FileStorageException();
                }
            }
            File.Move(temporary, path, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new FileStorageException();
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public async Task<ProctoringObjectDownload?> OpenAsync(ProctoringStoredObject source, CancellationToken cancellationToken)
    {
        var path = Resolve(source);
        try
        {
            var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
            try
            {
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(input, cancellationToken));
                input.Position = 0;
                return new ProctoringObjectDownload(input, input.Length, "video/mp4", null, hash);
            }
            catch
            {
                await input.DisposeAsync();
                throw;
            }
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new FileStorageException();
        }
    }

    public async Task<ProctoringStoredObject> PromoteAsync(ProctoringStoredObject source, string etag, string targetKey, CancellationToken cancellationToken)
    {
        using var input = await OpenAsync(source, cancellationToken) ?? throw new FileStorageException();
        if (input.ETag != etag)
        {
            throw new FileStorageException();
        }
        var target = new ProctoringStoredObject(source.Bucket, targetKey);
        await UploadLocalAsync(target, input.Content, input.SizeBytes, etag, cancellationToken);
        return target;
    }

    public Task<string> GetReadUrlAsync(ProctoringStoredObject source, DateTimeOffset expiresAt, string localReadPath, CancellationToken cancellationToken)
    {
        return Task.FromResult(localReadPath);
    }

    public Task DeleteAllVersionsAsync(ProctoringStoredObject source, CancellationToken cancellationToken)
    {
        try
        {
            File.Delete(Resolve(source));
            return Task.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new FileStorageException();
        }
    }
}
