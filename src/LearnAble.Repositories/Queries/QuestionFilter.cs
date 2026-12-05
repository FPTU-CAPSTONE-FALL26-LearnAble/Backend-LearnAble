using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;
public sealed class QuestionFilter
{
    public QuestionPurpose? Purpose { get; init; }
    public Guid? ExamTypeId { get; init; }
    public string? SearchTerm { get; init; }
    public Guid? TopicId { get; init; }
    public Guid? CreatedBy { get; init; }
    public QuestionType? QuestionType { get; init; }
    public QuestionDifficulty? Difficulty { get; init; }
    public QuestionStatus? Status { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
