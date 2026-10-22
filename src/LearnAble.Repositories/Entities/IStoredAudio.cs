namespace LearnAble.BE.Repositories.Entities;

public interface IStoredAudio
{
    Guid AudioId { get; set; }
    string Bucket { get; set; }
    string ObjectKey { get; set; }
    string OriginalFileName { get; set; }
    string ContentType { get; set; }
    long SizeBytes { get; set; }
    DateTimeOffset UploadedAt { get; set; }
    string? ContentSha256 { get; set; }
    Guid Revision { get; set; }
}
