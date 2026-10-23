using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class DepartmentFilter
{
    public string? SearchTerm { get; init; }
    public bool? IsActive { get; init; }
    public Guid? UniversityId { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
