using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class UserFilter
{
    public string? SearchTerm { get; init; }
    public UserRole? Role { get; init; }
    public UserStatus? Status { get; init; }
    public Guid? UniversityId { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
