namespace LearnAble.BE.Repositories.Entities;

public class QuestionAudio : IStoredAudio
{
    public Guid AudioId { get; set; } = Guid.NewGuid();
    public string Segment { get; set; } = "Question";
    public Guid QuestionId { get; set; }
    public string Bucket { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "audio/mpeg";
    public long SizeBytes { get; set; }
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ContentSha256 { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public Question Question { get; set; } = null!;
}
