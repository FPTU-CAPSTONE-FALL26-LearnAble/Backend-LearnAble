namespace LearnAble.BE.Repositories.Interfaces;

public interface ILocalTtsStorage
{
    Task<string> GetUploadUrlAsync(string bucket, string key, DateTimeOffset expiry, CancellationToken ct);
    Task<byte[]> ReadWaveAsync(string bucket, string key, CancellationToken ct);
    Task SealAsync(string bucket, string key, byte[] bytes, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}
