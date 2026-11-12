using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public sealed class ExamPaperVersion
{
    public Guid PaperVersionId { get; set; } = Guid.NewGuid();
    public Guid ExamPaperId { get; set; }
    public ExamPaper ExamPaper { get; set; } = null !;
    public Guid UniversityId { get; set; }
    public Guid SealedBy { get; set; }
    public int VersionNumber { get; set; }
    public int FormatVersion { get; set; } = 1;
    public string StorageBucket { get; set; } = "";
    public string EncryptedObjectKey { get; set; } = "";
    public string StorageVersionId { get; set; } = "";
    public string CiphertextSha256 { get; set; } = "";
    public string KeyId { get; set; } = "";
    public byte[] WrappedDataKey { get; set; } = [];
    public int QuestionCount { get; set; }
    public decimal TotalScore { get; set; }
    public PaperVersionStatus Status { get; set; }
    public DateTimeOffset SealedAt { get; set; }
    public DateTimeOffset? PublishedToPoolAt { get; set; }
    public uint Revision { get; set; }
}
