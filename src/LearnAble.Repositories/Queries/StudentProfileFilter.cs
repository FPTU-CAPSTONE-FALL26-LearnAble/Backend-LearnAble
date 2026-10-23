using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class StudentProfileFilter
{
    public Guid? UserId { get; init; }
    public Guid? MajorId { get; init; }
    public Guid? CurriculumId { get; init; }
    public EnrollmentStatus? EnrollmentStatus { get; init; }
    public short? IntakeYear { get; init; }
    public string SortBy { get; init; } = string.Empty;
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
}
