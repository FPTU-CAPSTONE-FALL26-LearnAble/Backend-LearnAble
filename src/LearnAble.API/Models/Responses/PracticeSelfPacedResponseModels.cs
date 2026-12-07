namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record PracticeActivityResponseModel(Guid ActivityId, Guid ExamPaperId, Guid SubjectId, string SubjectCode, string Name,
    string Status, int? DurationMinutes, string AccessScope, bool ShowAnswers, int QuestionCount, decimal MaxScore, Guid Revision,
    bool CanStart, string? StartBlockingReason, Guid? ActiveAttemptId);
public sealed record PracticeAttemptHistoryResponseModel(Guid AttemptId, int AttemptNumber, string Status, DateTimeOffset StartedAt,
    DateTimeOffset? DeadlineAt, DateTimeOffset? SubmittedAt, Guid Revision, PracticeResultRowResponseModel Result);
public sealed record PracticeAnswerSavedResponseModel(Guid AttemptId, Guid QuestionId, Guid OperationId, long AcceptedRevision,
    DateTimeOffset ServerSavedAt, DateTimeOffset ServerNow, DateTimeOffset? DeadlineAt, Guid Revision);
public sealed record PracticeActiveAttemptResponseModel(Guid ActiveAttemptId);
public sealed record PracticeProgressResponseModel(int TotalAttempts, int SubmittedAttempts, int AbandonedAttempts, Guid? LatestAttemptId,
    decimal? LatestScore, Guid? BestAttemptId, decimal? BestScore, decimal MaxScore);
