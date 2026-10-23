using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Services.Exams;

public sealed class S3ExamSettings { public string BucketName { get; set; } = "learnanble"; public string KeyPrefix { get; set; } = "exam"; }
public interface IExamObjectStorage
{
    Task CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}
