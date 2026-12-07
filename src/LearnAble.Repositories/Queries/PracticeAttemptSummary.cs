namespace LearnAble.BE.Repositories.Queries;

public sealed class PracticeAttemptSummary
{
    public Guid AttemptId { get; init; }
    public int AttemptNumber { get; init; }
    public string Status { get; init; } = "";
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? DeadlineAt { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }
    public Guid Revision { get; init; }
    public Guid StudentId { get; init; }
    public string StudentCode { get; init; } = "";
    public string StudentName { get; init; } = "";
    public string? SubmissionReason { get; init; }
    public string GradingStatus { get; init; } = "";
    public decimal? AutoScore { get; init; }
    public decimal? ManualScore { get; init; }
    public decimal? TotalScore { get; init; }
    public decimal PassScore { get; init; }
}
public sealed record PracticeProgressData(int TotalAttempts, int SubmittedAttempts, int AbandonedAttempts, Guid? LatestAttemptId,
    decimal? LatestScore, Guid? BestAttemptId, decimal? BestScore);
