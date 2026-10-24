using LearnAble.BE.Repositories.Enums;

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
    Guid? AttemptId
);
