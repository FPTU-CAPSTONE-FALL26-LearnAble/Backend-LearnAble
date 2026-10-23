using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamSeatAssignmentDto(
    Guid StudentExamSheetId,
    Guid EnrollmentId,
    Guid StudentId,
    Guid SeatId,
    string SeatCode,
    int RowNumber,
    int ColumnNumber,
    ExamAttendanceStatus AttendanceStatus
);
