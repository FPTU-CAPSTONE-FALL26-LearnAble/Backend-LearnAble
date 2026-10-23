using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class SubjectFilter
{
    public string? SearchTerm { get; init; }
    public Guid? DepartmentId { get; init; }
    public Guid? UniversityId { get; init; }
    public bool? IsActive { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
