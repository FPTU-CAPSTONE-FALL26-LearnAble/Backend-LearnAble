using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class LearningMaterialQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? UploadedBy { get; set; }
    public MaterialType? MaterialType { get; set; }
    public MaterialStatus? Status { get; set; }
    public OcrStatus? OcrStatus { get; set; }
    /// <summary>Available values : uploadedAt, title, fileSizeBytes. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "-UploadedAt";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
