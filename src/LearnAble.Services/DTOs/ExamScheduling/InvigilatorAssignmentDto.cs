using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record InvigilatorAssignmentDto(
    Guid AssignmentId,
    Guid ExamScheduleId,
    Guid LecturerId,
    string LecturerName,
    InvigilatorRole AssignmentRole,
    DateTimeOffset AssignedAt,
    InvigilatorAssignmentStatus Status
);
