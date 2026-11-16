namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamAttemptMonitoringState
{
    public Guid AttemptId { get; set; }
    public Guid ClientSessionId { get; set; }
    public long SequenceNumber { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public string CameraStatus { get; set; } = "Unknown";
    public ExamAttempt Attempt { get; set; } = null!;
}
