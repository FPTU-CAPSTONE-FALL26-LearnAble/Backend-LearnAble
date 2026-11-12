using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamSchedule
{
    public DateTimeOffset? ResultsReleasedAt { get; set; }
    public Guid? ResultsReleasedBy { get; set; }
    public Guid ResultsRevision { get; set; } = Guid.NewGuid();
    public int AttendancePolicyVersion { get; set; }
    public DateTimeOffset? AttendanceFinalizedAt { get; set; }
    public Guid ExamScheduleId { get; set; } = Guid.NewGuid();
    public Guid? InvigilationSlotId { get; set; }
    public InvigilationRegistrationSlot? InvigilationSlot { get; set; }
    public Guid ExamSubjectId { get; set; }
    public Guid ExamShiftId { get; set; }
    public Guid? RoomId { get; set; }
    public ExamRoom? Room { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public ExamRoom EffectiveRoom => Room ?? ExamShift.ExamRoom;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public Guid EffectiveRoomId => RoomId ?? ExamShift.ExamRoomId;
    public Guid? ExamPaperId { get; set; }
    public DateTimeOffset EntryOpensAt { get; set; }
    public DateTimeOffset EntryClosesAt { get; set; }
    public DateTimeOffset? OpenedAt { get; set; }
    public Guid? OpenedBy { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public ExamScheduleStatus Status { get; set; } = ExamScheduleStatus.Draft;
    public ExamSubject ExamSubject { get; set; } = null !;
    public ExamShift ExamShift { get; set; } = null !;
    public ExamPaper? ExamPaper { get; set; }
}
