namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamObjectStorage
{
    Task CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}
