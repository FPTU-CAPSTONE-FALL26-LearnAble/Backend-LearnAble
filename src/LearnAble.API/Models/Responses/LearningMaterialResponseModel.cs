namespace LearnAble.BE.API.Models.ResponseModel;

public class LearningMaterialResponseModel
{
    public bool HasManagedFile { get; set; }
    public Guid MaterialId { get; set; }
    public Guid TopicId { get; set; }
    public Guid UploadedBy { get; set; }
    public string UploaderRole { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string MaterialType { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? MimeType { get; set; }
    public long? FileSizeBytes { get; set; }
    public int? PageCount { get; set; }
    public string OcrStatus { get; set; } = string.Empty;
    public bool IsTtsReady { get; set; }
    public string IndexingStatus { get; set; } = string.Empty;
    public string? ProcessingError { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
