using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamAttendanceDto(
    Guid EnrollmentId,
    Guid StudentId,
    Guid SeatId,
    string SeatCode,
    ExamAttendanceStatus AttendanceStatus,
    DateTimeOffset? CheckedInAt,
    Guid? CheckedInBy,
    DateTimeOffset? CheckedOutAt,
    Guid? CheckedOutBy,
    DateTimeOffset? AbsentAt = null,
    Guid? AbsentBy = null,
    bool AbsenceRecordedAutomatically = false,
    uint AttendanceRevision = 0,
    bool Replayed = false
);
