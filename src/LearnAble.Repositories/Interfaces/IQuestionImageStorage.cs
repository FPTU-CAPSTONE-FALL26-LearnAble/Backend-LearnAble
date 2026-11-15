namespace LearnAble.BE.Repositories.Interfaces;

public interface IQuestionImageStorage
{
    Task UploadAsync(string bucket, string key, Stream content, string contentType, CancellationToken cancellationToken);
    Task DeleteAsync(string bucket, string key, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(string bucket, string key, CancellationToken cancellationToken);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken cancellationToken);
}
