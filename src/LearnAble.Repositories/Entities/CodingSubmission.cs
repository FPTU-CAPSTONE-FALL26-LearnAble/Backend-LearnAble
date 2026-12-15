namespace LearnAble.BE.Repositories.Entities;

public enum CodingJobStatus
{
    Pending,
    Dispatching,
    Running,
    Completed,
    InfrastructureFailed
}

public sealed class CodingSubmission
{
    public Guid SubmissionId { get; set; } = Guid.NewGuid();
    public long StepVersion { get; set; }
    public Guid UniversityId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? ExamAttemptId { get; set; }
    public Guid? PracticeAttemptId { get; set; }
    public Guid QuestionId { get; set; }
    public Guid OperationId { get; set; }
    public long AnswerRevision { get; set; }
    public int Sequence { get; set; }
    public bool IsSelected { get; set; }
    public bool IsRun { get; set; }
    public string LanguageCode { get; set; } = "python3";
    public string SourceCode { get; set; } = "";
    public CodingJobStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset NextRunAt { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public decimal? Score { get; set; }
    public string? ErrorCode { get; set; }
    public int QueueBackoffs { get; set; }
    public string? PublicResultJson { get; set; }
    public ICollection<CodingExecution> Executions { get; set; } = new List<CodingExecution>();
}

public sealed class CodingExecution
{
    public Guid ExecutionId { get; set; } = Guid.NewGuid();
    public Guid SubmissionId { get; set; }
    public int TestIndex { get; set; }
    public int AttemptNumber { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public string? Token { get; set; }
    public string? Outcome { get; set; }
    public int TransientErrors { get; set; }
}
