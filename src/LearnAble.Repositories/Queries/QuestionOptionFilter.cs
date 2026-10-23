using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class QuestionOptionFilter
{
    public string? SearchTerm { get; init; }
    public Guid? QuestionId { get; init; }
    public bool? IsCorrect { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
