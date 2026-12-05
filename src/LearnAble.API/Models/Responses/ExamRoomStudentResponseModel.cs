using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamRoomStudentResponseModel(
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
    string ETag = "", bool HasPhoto = false);
