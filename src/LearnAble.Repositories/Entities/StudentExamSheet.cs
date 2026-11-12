using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class StudentExamSheet
{
    public Guid StudentExamSheetId { get; set; } = Guid.NewGuid();
    public Guid EnrollmentId { get; set; }
    public Guid SeatId { get; set; }
    public DateTimeOffset? CheckedInAt { get; set; }
    public Guid? CheckedInBy { get; set; }
    public DateTimeOffset? CheckedOutAt { get; set; }
    public Guid? CheckedOutBy { get; set; }
    public ExamAttendanceStatus AttendanceStatus { get; set; } = ExamAttendanceStatus.NotCheckedIn;
    public DateTimeOffset? AbsentAt { get; set; }
    public Guid? AbsentBy { get; set; }
    public bool AbsenceRecordedAutomatically { get; set; }
    public uint AttendanceRevision { get; set; }
    public string? Notes { get; set; }
    public ExamEnrollment Enrollment { get; set; } = null !;
    public RoomSeat Seat { get; set; } = null !;
}
