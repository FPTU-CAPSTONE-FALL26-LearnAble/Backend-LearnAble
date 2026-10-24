using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamSeatMapResponseModel(
    Guid ExamScheduleId,
    Guid ExamShiftId,
    Guid ExamRoomId,
    string RoomName,
    ExamScheduleStatus ScheduleStatus,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    List<ExamSeatMapItemResponseModel> Seats
);
