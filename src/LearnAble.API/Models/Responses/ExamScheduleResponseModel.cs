using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamScheduleResponseModel(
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
