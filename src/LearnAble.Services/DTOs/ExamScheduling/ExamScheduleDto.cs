using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamScheduleDto(
    Guid ExamScheduleId,
    Guid ExamSubjectId,
    string ExamName,
    Guid ExamShiftId,
    Guid ExamRoomId,
    string RoomName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset EntryOpensAt,
    DateTimeOffset EntryClosesAt,
    DateTimeOffset? OpenedAt,
    Guid? OpenedBy,
    DateTimeOffset? ClosedAt,
    ExamScheduleStatus Status,
    Guid? InvigilationSlotId = null
);
