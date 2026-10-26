using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamConflictDto(string Type, Guid ResourceId, Guid ExamScheduleId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
