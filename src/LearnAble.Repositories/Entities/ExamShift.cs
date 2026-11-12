using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamShift
{
    public Guid ExamShiftId { get; set; } = Guid.NewGuid();
    public Guid ExamRoomId { get; set; }
    // Legacy primary-room link is retained for old API contracts; shared schedules own their room.
    public Guid? SharedExamSubjectId { get; set; }
    public ExamSubject? SharedExamSubject { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? OpenedAt { get; set; }
    public Guid? OpenedBy { get; set; }
    public uint Revision { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public ExamShiftStatus Status { get; set; } = ExamShiftStatus.Planned;
    public ExamRoom ExamRoom { get; set; } = null !;
}
