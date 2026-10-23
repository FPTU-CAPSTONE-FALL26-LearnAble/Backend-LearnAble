using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class LearningMaterialFilter
{
    public string? SearchTerm { get; init; }
    public Guid? TopicId { get; init; }
    public Guid? UploadedBy { get; init; }
    public MaterialType? MaterialType { get; init; }
    public MaterialStatus? Status { get; init; }
    public OcrStatus? OcrStatus { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
