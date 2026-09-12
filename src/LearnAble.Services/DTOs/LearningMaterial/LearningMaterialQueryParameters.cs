using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public class LearningMaterialQueryParameters
{
    public string? SearchTerm { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? UploadedBy { get; set; }
    public MaterialType? MaterialType { get; set; }
    public MaterialStatus? Status { get; set; }
    public OcrStatus? OcrStatus { get; set; }

    public string SortBy { get; set; } = "-UploadedAt";

    private int _pageNumber = 1;
    public int PageNumber
    {
        get => _pageNumber;
        set => _pageNumber = value < 1 ? 1 : value;
    }

    private int _pageSize = 10;
    private const int MaxPageSize = 100;
    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value switch
        {
            < 1 => 10,
            > MaxPageSize => MaxPageSize,
            _ => value
        };
    }
}
