using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;
public sealed record ExamRoomStudentFilter(int PageNumber = 1, int PageSize = 20, string? Search = null, ExamAttendanceStatus? AttendanceStatus = null);
