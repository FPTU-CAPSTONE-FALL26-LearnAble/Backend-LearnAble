using LearnAble.BE.Repositories.Enums;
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
    Guid? CheckedOutBy
);
