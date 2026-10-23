using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamEnrollmentResponseModel(
    Guid EnrollmentId,
    Guid ExamScheduleId,
    Guid StudentId,
    string StudentName,
    int ExtraTimeMinutes,
    string? AccommodationNotes,
    DateTimeOffset RegisteredAt,
    ExamEnrollmentStatus Status
);
