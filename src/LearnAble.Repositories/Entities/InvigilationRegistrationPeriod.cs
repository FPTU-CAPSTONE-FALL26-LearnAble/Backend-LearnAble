using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class InvigilationRegistrationPeriod
{
    public Guid PeriodId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public Guid SemesterId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly ExamFromDate { get; set; }
    public DateOnly ExamToDate { get; set; }
    public DateTimeOffset RegistrationOpensAt { get; set; }
    public DateTimeOffset RegistrationClosesAt { get; set; }
    public InvigilationPeriodStatus Status { get; set; } = InvigilationPeriodStatus.Draft;
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public Semester Semester { get; set; } = null!;
}
