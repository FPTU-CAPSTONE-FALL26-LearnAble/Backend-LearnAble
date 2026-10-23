using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamShiftResponseModel(
    Guid ExamShiftId,
    Guid ExamRoomId,
    string RoomName,
    string Name,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ExamShiftStatus Status
);
