using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamAttemptIntegrityReview
{
    public Guid AttemptId { get; set; }
    public Guid UniversityId { get; set; }
    public ExamIntegrityStatus Status { get; set; } = ExamIntegrityStatus.PendingReview;
    public Guid Revision { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid? ResolvedBy { get; set; }
    public string? DecisionReason { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;
}
