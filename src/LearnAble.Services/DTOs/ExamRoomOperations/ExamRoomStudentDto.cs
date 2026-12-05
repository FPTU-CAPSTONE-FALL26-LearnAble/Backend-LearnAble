using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamRoomStudentDto(
    Guid EnrollmentId,
    Guid StudentId,
    string StudentCode,
    string StudentName,
    Guid? SeatId,
    string? SeatCode,
    ExamAttendanceStatus AttendanceStatus,
    DateTimeOffset? CheckedInAt,
    Guid? CheckedInBy,
    DateTimeOffset? CheckedOutAt,
    Guid? CheckedOutBy,
    ExamAttemptProgress AttemptProgress,
    Guid? AttemptId,
    DateTimeOffset? AbsentAt = null,
    Guid? AbsentBy = null,
    bool AbsenceRecordedAutomatically = false,
    uint AttendanceRevision = 0,
    bool HasPhoto = false
);
