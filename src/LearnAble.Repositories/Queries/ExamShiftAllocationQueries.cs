using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed class ExamInvigilatorAccount
{
    public Guid UserId { get; init; }
    public string UserCode { get; init; } = "";
    public string FullName { get; init; } = "";
    public UserRole Role { get; init; }
    public UserStatus Status { get; init; }
    public bool HasProfile { get; init; }
    public Guid? DepartmentId { get; init; }
    public bool HasConflict { get; init; }
    public bool IsRegistered { get; init; }
}
