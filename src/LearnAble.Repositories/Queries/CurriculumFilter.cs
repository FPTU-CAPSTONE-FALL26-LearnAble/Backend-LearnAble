using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class CurriculumFilter
{
    public string? SearchTerm { get; init; }
    public Guid? MajorId { get; init; }
    public CurriculumStatus? Status { get; init; }
    public short? IntakeYear { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
