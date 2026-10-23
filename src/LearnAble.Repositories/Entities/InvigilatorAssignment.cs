using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class InvigilatorAssignment
{
    public Guid AssignmentId { get; set; } = Guid.NewGuid();
    public Guid ExamScheduleId { get; set; }
    public Guid LecturerId { get; set; }
    public InvigilatorRole AssignmentRole { get; set; }
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
    public InvigilatorAssignmentStatus Status { get; set; } = InvigilatorAssignmentStatus.Assigned;
    public ExamSchedule ExamSchedule { get; set; } = null !;
    public LecturerProfile Lecturer { get; set; } = null !;
}
