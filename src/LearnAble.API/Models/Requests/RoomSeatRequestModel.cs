using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record RoomSeatRequestModel(
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    bool IsAvailable = true,
    bool HasComputer = true,
    bool HasCamera = false,
    string? Notes = null
);
