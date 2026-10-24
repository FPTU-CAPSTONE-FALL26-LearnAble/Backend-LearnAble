using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamSeatMapItemResponseModel(
    Guid SeatId,
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    bool IsAvailable,
    bool HasComputer,
    bool HasCamera,
    ExamRoomStudentResponseModel? Student
);
