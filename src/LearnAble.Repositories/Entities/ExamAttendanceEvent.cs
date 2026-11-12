using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public sealed class ExamAttendanceEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public Guid EnrollmentId { get; set; }
    public ExamEnrollment Enrollment { get; set; } = null !;
    public Guid UniversityId { get; set; }
    public Guid OperationId { get; set; }
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public ExamAttendanceStatus PreviousStatus { get; set; }
    public ExamAttendanceStatus NewStatus { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset EffectiveAt { get; set; }
    public string? Note { get; set; }
}
