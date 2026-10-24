using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed class ExamRoomStudentQueryRequestModel
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public ExamAttendanceStatus? AttendanceStatus { get; set; }
}
