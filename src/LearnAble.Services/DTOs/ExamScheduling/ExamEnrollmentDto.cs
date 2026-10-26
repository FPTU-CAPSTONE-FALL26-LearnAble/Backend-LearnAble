using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamEnrollmentDto(
    Guid EnrollmentId,
    Guid ExamScheduleId,
    Guid StudentId,
    string StudentName,
    int ExtraTimeMinutes,
    string? AccommodationNotes,
    DateTimeOffset RegisteredAt,
    ExamEnrollmentStatus Status
);
