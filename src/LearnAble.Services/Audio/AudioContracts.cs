namespace LearnAble.BE.Services.Audio;

public sealed class S3AudioSettings
{
    public string BucketName { get; set; } = "learnanble";
    public string Region { get; set; } = "ap-southeast-2";
    public string KeyPrefix { get; set; } = "audio";
}

public record AudioFileDto(Guid AudioId, string OriginalFileName, string ContentType, long SizeBytes, DateTimeOffset UploadedAt);
public record AudioUploadResult(AudioFileDto Audio, bool Created);
public record AudioPlaybackDto(AudioFileDto Audio, string Url, DateTimeOffset ExpiresAt);

public interface IAudioObjectStorage
{
    Task UploadAsync(string bucket, string key, Stream data, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}

public interface IQuestionAudioService
{
    Task<AudioUploadResult> UploadQuestionAsync(Guid questionId, string fileName, Stream data, CancellationToken ct);
    Task<AudioUploadResult> UploadOptionAsync(Guid optionId, string fileName, Stream data, CancellationToken ct);
    Task<AudioPlaybackDto> GetQuestionAsync(Guid questionId, CancellationToken ct);
    Task<AudioPlaybackDto> GetOptionAsync(Guid optionId, CancellationToken ct);
    Task RemoveQuestionAudioAsync(Guid questionId, CancellationToken ct = default);
    Task RemoveOptionAudioAsync(Guid optionId, CancellationToken ct = default);
}

public sealed class AudioStorageException : Exception
{
    public AudioStorageException() : base("Audio storage is unavailable. Check AWS configuration and bucket permissions.") { }
}

public sealed class AudioConflictException : Exception
{
    public AudioConflictException() : base("Audio changed concurrently. Reload and retry the operation.") { }
}
