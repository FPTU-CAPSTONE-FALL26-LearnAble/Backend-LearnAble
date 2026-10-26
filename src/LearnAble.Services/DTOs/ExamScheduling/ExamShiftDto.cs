using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamShiftDto(
    Guid ExamShiftId,
    Guid ExamRoomId,
    string RoomName,
    string Name,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ExamShiftStatus Status
);
