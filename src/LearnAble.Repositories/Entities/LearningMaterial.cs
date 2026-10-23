using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class LearningMaterial
{
    public Guid MaterialId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public string? Bucket { get; set; }
    public string? ObjectKey { get; set; }
    public string? FileSha256 { get; set; }
    public string? TextSha256 { get; set; }
    public Guid Revision { get; set; }
    public Guid TopicId { get; set; }
    public Guid UploadedBy { get; set; }
    public UserRole UploaderRole { get; set; } = UserRole.Lecturer;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public MaterialType MaterialType { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? MimeType { get; set; }
    public long? FileSizeBytes { get; set; }
    public int? PageCount { get; set; }
    public OcrStatus OcrStatus { get; set; } = OcrStatus.Pending;
    public string? OcrText { get; set; }
    public bool IsTtsReady { get; set; } = false;
    public IndexingStatus IndexingStatus { get; set; } = IndexingStatus.Pending;
    public string? ProcessingError { get; set; }
    public MaterialStatus Status { get; set; } = MaterialStatus.Draft;
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Topic Topic { get; set; } = null!;
    public AppUser UploadedByUser { get; set; } = null!;
}
