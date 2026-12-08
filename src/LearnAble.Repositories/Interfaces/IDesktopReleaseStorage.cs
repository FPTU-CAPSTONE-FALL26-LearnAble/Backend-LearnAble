namespace LearnAble.BE.Repositories.Interfaces;

public interface IDesktopReleaseStorage
{
    Task UploadAsync(string bucket, string key, Stream content, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}
