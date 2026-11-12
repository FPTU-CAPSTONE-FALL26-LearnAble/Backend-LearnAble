using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamAttendanceResponseModel(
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
    bool Replayed = false,
    string ETag = "");
