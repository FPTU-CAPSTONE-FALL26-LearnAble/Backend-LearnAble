using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamSeatAssignmentResponseModel(
    Guid StudentExamSheetId,
    Guid EnrollmentId,
    Guid StudentId,
    Guid SeatId,
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    ExamAttendanceStatus AttendanceStatus
);
