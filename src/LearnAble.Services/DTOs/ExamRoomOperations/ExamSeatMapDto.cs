using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamSeatMapDto(
    Guid ExamScheduleId,
    Guid ExamShiftId,
    Guid ExamRoomId,
    string RoomName,
    ExamScheduleStatus ScheduleStatus,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    List<ExamSeatMapItemDto> Seats
);
