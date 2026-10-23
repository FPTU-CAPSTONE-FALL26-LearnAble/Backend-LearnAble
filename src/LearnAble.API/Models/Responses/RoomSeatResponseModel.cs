using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record RoomSeatResponseModel(
    Guid SeatId,
    Guid ExamRoomId,
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    bool IsAvailable,
    bool HasComputer,
    bool HasCamera,
    string? Notes
);
