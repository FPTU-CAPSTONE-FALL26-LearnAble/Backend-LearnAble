namespace LearnAble.BE.API.Models.RequestModel;

public sealed record PracticeActivityRequestModel(Guid ExamPaperId, string Name, int? DurationMinutes = null, bool ShowAnswers = false, string AccessScope = "Curriculum");
public sealed record PracticeActivityUpdateModel(Guid ExpectedRevision, string Name, int? DurationMinutes, bool ShowAnswers, string AccessScope);
public sealed record PracticeActivityQueryModel(int Page = 1, int PageSize = 20, string? Search = null, Guid? SubjectId = null);
public sealed record PracticeRevisionRequestModel(Guid ExpectedRevision);
public sealed record PracticeStartRequestModel(Guid OperationId);
public sealed record PracticeAbandonRequestModel(Guid OperationId, Guid ExpectedRevision);
