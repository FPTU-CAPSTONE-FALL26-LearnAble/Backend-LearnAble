namespace LearnAble.BE.Repositories.Entities;

public sealed class PracticeSession
{
    public Guid PracticeSessionId { get; set; } = Guid.NewGuid();
    public Guid ExamPaperId { get; set; }
    public ExamPaper ExamPaper { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Mode { get; set; } = "Scheduled";
    public string AccessScope { get; set; } = "Curriculum";
    public DateTimeOffset? OpensAt { get; set; }
    public DateTimeOffset? ClosesAt { get; set; }
    public int? DurationMinutes { get; set; }
    public string Status { get; set; } = "Draft";
    public string? ScenarioSnapshot { get; set; }
    public bool PreserveQuestionOrder { get; set; }
    public string SnapshotJson { get; set; } = "[]";
    public decimal PassScore { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public DateTimeOffset? ReleasedAt { get; set; }
    public bool ShowAnswers { get; set; }
    public List<PracticeParticipant> Participants { get; set; } = [];
}
public sealed class PracticeParticipant
{
    public Guid PracticeParticipantId { get; set; } = Guid.NewGuid();
    public Guid PracticeSessionId { get; set; }
    public PracticeSession Session { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public int ExtraTimeMinutes { get; set; }
    public string? AccommodationNotes { get; set; }
    public List<PracticeAttempt> Attempts { get; set; } = [];
    // Compatibility for the single-attempt Scheduled flow only.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public PracticeAttempt? Attempt
    {
        get => Attempts.SingleOrDefault();
        set { Attempts.Clear(); if (value is not null) { Attempts.Add(value); } }
    }
}
public sealed class PracticeAttempt
{
    public Guid PracticeAttemptId { get; set; } = Guid.NewGuid();
    public Guid PracticeParticipantId { get; set; }
    public PracticeParticipant Participant { get; set; } = null!;
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? DeadlineAt { get; set; }
    public int AttemptNumber { get; set; } = 1;
    public Guid StartOperationId { get; set; } = Guid.NewGuid();
    public Guid? EndOperationId { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public string Status { get; set; } = "Active";
    public decimal PassScore { get; set; }
    public bool ShowAnswers { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public string? SubmissionReason { get; set; }
    public string? ScenarioSnapshot { get; set; }
    public bool PreserveQuestionOrder { get; set; }
    public string SnapshotJson { get; set; } = "[]";
    public ICollection<CodingSubmission> CodingSubmissions { get; set; } = new List<CodingSubmission>();
    public List<PracticeAnswer> Answers { get; set; } = [];
}
public sealed class PracticeAnswer
{
    public Guid PracticeAttemptId { get; set; }
    public PracticeAttempt Attempt { get; set; } = null!;
    public Guid QuestionId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public long Revision { get; set; }
    public Guid OperationId { get; set; }
    public decimal? Score { get; set; }
    public DateTimeOffset? SavedAt { get; set; }
    public Guid? GradedBy { get; set; }
    public DateTimeOffset? GradedAt { get; set; }
    public string? Feedback { get; set; }
}
