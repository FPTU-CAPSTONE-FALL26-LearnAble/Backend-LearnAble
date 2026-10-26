using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamRoomStudentQueryParameters(int PageNumber = 1, int PageSize = 20, string? Search = null, ExamAttendanceStatus? AttendanceStatus = null);
