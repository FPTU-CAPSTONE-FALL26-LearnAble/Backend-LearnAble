using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamAttempt
{
    public string? ScenarioSnapshot { get; set; }
    public Guid AttemptId { get; set; } = Guid.NewGuid();
    public Guid EnrollmentId { get; set; }
    public Guid ExamPaperId { get; set; }
    public int PaperVersion { get; set; }
    public ExamAttemptStatus Status { get; set; } = ExamAttemptStatus.Active;
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset DeadlineAt { get; set; }
    public DateTimeOffset ShiftEndsAt { get; set; }
    public int DurationMinutes { get; set; }
    public int ExtraTimeMinutes { get; set; }
    public bool ActivityLoggingEnabled { get; set; }
    public string? ActivityPolicyVersion { get; set; }
    public int ActivityRetentionDays { get; set; }
    public int ActivityUploadGraceSeconds { get; set; }
    public bool RecordingRequired { get; set; }
    public int RecordingRetentionDays { get; set; }
    public string? RecordingPolicyVersion { get; set; }
    public CameraUnavailablePolicy? RecordingCameraUnavailablePolicy { get; set; }
    public int RecordingUploadGraceSeconds { get; set; }
    public int SnapshotVersion { get; set; } = 1;
    public Guid? PaperVersionId { get; set; }
    public ExamPaperVersion? SealedPaperVersion { get; set; }
    public ExamScoringPolicy? SnapshotScoringPolicy { get; set; }
    public ExamSubmissionReason? SubmissionReason { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? FinalizedAt { get; set; }
    public Guid? ReceiptId { get; set; }
    public string? ReceiptJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public uint RowVersion { get; set; }
    public ExamAttemptIntegrityReview? IntegrityReview { get; set; }
    public ExamEnrollment Enrollment { get; set; } = null !;
    public ExamPaper ExamPaper { get; set; } = null !;
    public ICollection<AttemptQuestionSnapshot> Questions { get; set; } = new List<AttemptQuestionSnapshot>();
}
