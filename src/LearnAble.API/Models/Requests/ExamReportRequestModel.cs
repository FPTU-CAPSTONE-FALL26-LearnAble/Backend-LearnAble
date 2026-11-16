namespace LearnAble.BE.API.Models.RequestModel;

public sealed class ExamReportRequestModel
{
    public Guid? ShiftId { get; set; }
    public Guid? RoomId { get; set; }
    public string? StudentKeyword { get; set; }
    public string? AttendanceStatus { get; set; }
    public string? AttemptStatus { get; set; }
    public string? GradingStatus { get; set; }
    public string? IntegrityStatus { get; set; }
    public string? Source { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
