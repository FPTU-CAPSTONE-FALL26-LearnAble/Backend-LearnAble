using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamAttemptIntegrityEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public Guid? ActorId { get; set; }
    public string Source { get; set; } = "Manual";
    public string? ReasonCode { get; set; }
    public AppUser? Actor { get; set; }
    public Guid OperationId { get; set; }
    public ExamIntegrityEventType EventType { get; set; }
    public ExamIntegrityReportKind? ReportKind { get; set; }
    public string Reason { get; set; } = "";
    public long? AttemptOffsetMs { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string RequestHash { get; set; } = "";
    public ExamAttemptIntegrityReview Review { get; set; } = null!;
}
