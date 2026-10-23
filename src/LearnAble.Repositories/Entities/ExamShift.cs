using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamShift
{
    public Guid ExamShiftId { get; set; } = Guid.NewGuid();
    public Guid ExamRoomId { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public ExamShiftStatus Status { get; set; } = ExamShiftStatus.Planned;
    public ExamRoom ExamRoom { get; set; } = null !;
}
