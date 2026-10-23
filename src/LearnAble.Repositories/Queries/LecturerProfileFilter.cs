using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class LecturerProfileFilter
{
    public string? SearchTerm { get; init; }
    public Guid? UserId { get; init; }
    public Guid? DepartmentId { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
