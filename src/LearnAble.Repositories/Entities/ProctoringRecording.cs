using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class ProctoringRecording
{
    public Guid RecordingId { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public Guid UniversityId { get; set; }
    public Guid ClientRecordingId { get; set; }
    public ProctoringRecordingStatus Status { get; set; } = ProctoringRecordingStatus.Recording;
    public string StorageBucket { get; set; } = "";
    public string StoragePrefix { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int? LastSequenceNumber { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public ExamAttempt Attempt { get; set; } = null!;
}
