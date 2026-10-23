using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamShiftRequest(Guid ExamRoomId, string Name, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
