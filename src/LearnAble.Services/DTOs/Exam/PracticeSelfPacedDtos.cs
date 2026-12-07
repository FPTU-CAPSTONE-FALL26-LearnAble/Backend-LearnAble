namespace LearnAble.BE.Services.DTOs;

public sealed record PracticeActivityRequest(Guid ExamPaperId, string Name, int? DurationMinutes = null, bool ShowAnswers = false, string AccessScope = "Curriculum");
public sealed record PracticeActivityUpdate(Guid ExpectedRevision, string Name, int? DurationMinutes, bool ShowAnswers, string AccessScope);
public sealed record PracticeActivityQuery(int Page = 1, int PageSize = 20, string? Search = null, Guid? SubjectId = null);
public sealed record PracticeActivityDto(Guid ActivityId, Guid ExamPaperId, Guid SubjectId, string SubjectCode, string Name,
    string Status, int? DurationMinutes, string AccessScope, bool ShowAnswers, int QuestionCount, decimal MaxScore, Guid Revision,
    bool CanStart, string? StartBlockingReason, Guid? ActiveAttemptId);
public sealed record PracticeAttemptHistoryDto(Guid AttemptId, int AttemptNumber, string Status, DateTimeOffset StartedAt,
    DateTimeOffset? DeadlineAt, DateTimeOffset? SubmittedAt, Guid Revision, PracticeResultRow Result);
public sealed record PracticeAnswerSavedDto(Guid AttemptId, Guid QuestionId, Guid OperationId, long AcceptedRevision,
    DateTimeOffset ServerSavedAt, DateTimeOffset ServerNow, DateTimeOffset? DeadlineAt, Guid Revision);
public sealed record PracticeAttemptEndRequest(Guid OperationId, Guid ExpectedRevision);
public sealed record PracticeProgressDto(int TotalAttempts, int SubmittedAttempts, int AbandonedAttempts, Guid? LatestAttemptId,
    decimal? LatestScore, Guid? BestAttemptId, decimal? BestScore, decimal MaxScore);
