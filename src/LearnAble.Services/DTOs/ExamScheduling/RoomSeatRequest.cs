using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record RoomSeatRequest(
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    bool IsAvailable = true,
    bool HasComputer = true,
    bool HasCamera = false,
    string? Notes = null
);
