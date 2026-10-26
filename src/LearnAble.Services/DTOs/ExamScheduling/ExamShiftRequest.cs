using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamShiftRequest(Guid ExamRoomId, string Name, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
