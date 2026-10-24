using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamSeatMapItemDto(
    Guid SeatId,
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    bool IsAvailable,
    bool HasComputer,
    bool HasCamera,
    ExamRoomStudentDto? Student
);
