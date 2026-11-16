namespace LearnAble.BE.API.Models.RequestModel;

public sealed class IntegrityReviewSearchRequestModel
{
    public string? Status { get; set; }
    public string? Source { get; set; }
    public string? ReasonCode { get; set; }
    public string? IncidentStatus { get; set; }
    public Guid? ScheduleId { get; set; }
    public Guid? ExamShiftId { get; set; }
    public string? StudentKeyword { get; set; }
    public DateTimeOffset? FlaggedFrom { get; set; }
    public DateTimeOffset? FlaggedTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string Sort { get; set; } = "UpdatedDesc";
}
