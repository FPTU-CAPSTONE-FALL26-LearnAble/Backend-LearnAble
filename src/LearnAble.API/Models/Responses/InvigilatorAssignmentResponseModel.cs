using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record InvigilatorAssignmentResponseModel(
    Guid AssignmentId,
    Guid ExamScheduleId,
    Guid LecturerId,
    string LecturerName,
    InvigilatorRole AssignmentRole,
    DateTimeOffset AssignedAt,
    InvigilatorAssignmentStatus Status
);
