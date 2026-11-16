namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamAttemptSignalIncident
{
    public Guid IncidentId { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
    public DateTimeOffset? RecoveredAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public Guid? IntegrityEventId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;
}
