namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record PracticeSessionResponseModel(Guid SessionId, Guid ExamSubjectId, Guid ExamPaperId, string Name, string Status,
    DateTimeOffset OpensAt, DateTimeOffset ClosesAt, int DurationMinutes, int Registered, Guid Revision, DateTimeOffset? ReleasedAt);
public sealed record PracticeAttemptResponseModel(Guid AttemptId, Guid SessionId, string Status, DateTimeOffset StartedAt, DateTimeOffset? DeadlineAt,
    DateTimeOffset? SubmittedAt, string? SubmissionReason, DateTimeOffset ServerNow, IReadOnlyList<StudentQuestionResponseModel> Questions, IReadOnlyList<StoredAnswerResponseModel> Answers, ExamScenarioResponseModel? Scenario = null, int AttemptNumber = 1, Guid? Revision = null);
public sealed record PracticeResultRowResponseModel(Guid StudentId, string StudentCode, string StudentName, Guid? AttemptId, string Participation,
    DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? DeadlineAt, string? SubmissionReason, string GradingStatus,
    decimal? AutoScore, decimal? ManualScore, decimal? TotalScore, decimal MaxScore, decimal? ScoreOnTen, bool? Passed);
public sealed record PracticeResultsResponseModel(PracticeSessionResponseModel Session, IReadOnlyList<PracticeResultRowResponseModel> Students);
public sealed record PracticeGradingResponseModel(Guid AttemptId, Guid Revision, IReadOnlyList<ExamQuestionGradeResponseModel> Questions, ExamScenarioResponseModel? Scenario = null);
public sealed record PracticeStudentResultResponseModel(PracticeResultRowResponseModel Result, IReadOnlyList<ExamQuestionGradeResponseModel>? Review, ExamScenarioResponseModel? Scenario = null);
