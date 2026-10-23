using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record RoomSeatDto(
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
