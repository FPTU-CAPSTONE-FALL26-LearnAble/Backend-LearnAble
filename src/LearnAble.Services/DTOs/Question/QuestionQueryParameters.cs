using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public class QuestionQueryParameters
{
    public QuestionPurpose? Purpose { get; set; }
    public Guid? ExamTypeId { get; set; }
    public string? SearchTerm { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? CreatedBy { get; set; }
    public QuestionType? QuestionType { get; set; }
    public QuestionDifficulty? Difficulty { get; set; }
    public QuestionStatus? Status { get; set; }
    public string SortBy { get; set; } = "-CreatedAt";

    private int _pageNumber = 1;
    public int PageNumber { get => _pageNumber; set => _pageNumber = value < 1 ? 1 : value; }

    private int _pageSize = 10;
    private const int MaxPageSize = 100;
    public int PageSize { get => _pageSize; set => _pageSize = value switch
        {
            < 1 => 10,
            > MaxPageSize => MaxPageSize,
            _ => value
        }; }
}
