namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamActivitySession
{
    public Guid SessionId { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public Guid UniversityId { get; set; }
    public Guid ClientSessionId { get; set; }
    public DateTimeOffset ClientStartedAt { get; set; }
    public DateTimeOffset ServerStartedAt { get; set; }
    public DateTimeOffset? TimelineAnchorAt { get; set; }
    public string TimeBasis { get; set; } = "Unknown";
    public DateTimeOffset LastReceivedAt { get; set; }
    public int SchemaVersion { get; set; } = 1;
    public DateTimeOffset ExpiresAt { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;
}
