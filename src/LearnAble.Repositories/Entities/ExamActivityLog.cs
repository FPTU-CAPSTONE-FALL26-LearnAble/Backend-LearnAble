using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamActivityLog
{
    public Guid ActivityId { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public Guid SessionId { get; set; }
    public Guid ClientEventId { get; set; }
    public long SequenceNumber { get; set; }
    public ExamActivityEventType EventType { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public long ClientElapsedMs { get; set; }
    public long? AttemptOffsetMs { get; set; }
    public string TimeBasis { get; set; } = "Unknown";
    public Guid? ExamQuestionId { get; set; }
    public string Metadata { get; set; } = "{}";
    public string EventHash { get; set; } = "";
    public ExamActivitySession Session { get; set; } = null!;
    public ExamAttempt Attempt { get; set; } = null!;
    public AttemptQuestionSnapshot? Question { get; set; }
}
