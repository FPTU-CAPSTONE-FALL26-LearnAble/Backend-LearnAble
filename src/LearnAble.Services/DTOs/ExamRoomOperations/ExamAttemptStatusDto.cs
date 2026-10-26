using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamAttemptStatusDto(Guid EnrollmentId, ExamAttemptProgress Progress, Guid? AttemptId = null);
