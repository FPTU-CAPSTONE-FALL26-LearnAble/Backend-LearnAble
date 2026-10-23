using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class UniversityFilter
{
    public string? SearchTerm { get; init; }
    public UniversityStatus? Status { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
