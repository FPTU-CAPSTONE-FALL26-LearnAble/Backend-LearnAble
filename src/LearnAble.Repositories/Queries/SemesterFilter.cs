using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class SemesterFilter
{
    public string? SearchTerm { get; init; }
    public SemesterStatus? Status { get; init; }
    public string? AcademicYear { get; init; }
    public Guid? UniversityId { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
