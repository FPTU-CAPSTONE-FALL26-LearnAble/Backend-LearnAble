namespace LearnAble.BE.Repositories.Interfaces;

public interface IMaterialObjectStorage
{
    Task<byte[]> ReadDocumentAsync(string bucket, string key, CancellationToken ct);
    Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}
