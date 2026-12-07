namespace LearnAble.BE.Services.DTOs;
public sealed record CreatePracticeSessionRequest(Guid ExamPaperId, string Name, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, int DurationMinutes);
public sealed record PracticeStudentSelection(Guid StudentId, int ExtraTimeMinutes = 0, string? AccommodationNotes = null);
public sealed record SetPracticeStudentsRequest(Guid ExpectedRevision, List<PracticeStudentSelection> Students);
public sealed record PracticeTransitionRequest(Guid ExpectedRevision, string Action);
public sealed record PracticeReleaseRequest(Guid ExpectedRevision, bool ShowAnswers = false);
public sealed record PracticeGradeRequest(Guid ExpectedRevision, decimal Score, string? Feedback = null);
public sealed record PracticeSessionDto(Guid SessionId, Guid ExamSubjectId, Guid ExamPaperId, string Name, string Status,
    DateTimeOffset OpensAt, DateTimeOffset ClosesAt, int DurationMinutes, int Registered, Guid Revision, DateTimeOffset? ReleasedAt);
public sealed record PracticeFrozenQuestion(Guid QuestionId, int Position, decimal MaxScore, FrozenQuestion Snapshot);
public sealed record PracticeAttemptDto(Guid AttemptId, Guid SessionId, string Status, DateTimeOffset StartedAt, DateTimeOffset? DeadlineAt,
    DateTimeOffset? SubmittedAt, string? SubmissionReason, DateTimeOffset ServerNow, IReadOnlyList<StudentQuestionDto> Questions, IReadOnlyList<StoredAnswerDto> Answers, ExamScenarioView? Scenario = null, int AttemptNumber = 1, Guid? Revision = null);
public sealed record PracticeResultRow(Guid StudentId, string StudentCode, string StudentName, Guid? AttemptId, string Participation,
    DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? DeadlineAt, string? SubmissionReason, string GradingStatus,
    decimal? AutoScore, decimal? ManualScore, decimal? TotalScore, decimal MaxScore, decimal? ScoreOnTen, bool? Passed);
public sealed record PracticeResultsDto(PracticeSessionDto Session, IReadOnlyList<PracticeResultRow> Students);
public sealed record PracticeGradingDto(Guid AttemptId, Guid Revision, IReadOnlyList<ExamQuestionGradeDto> Questions, ExamScenarioView? Scenario = null);
public sealed record PracticeStudentResultDto(PracticeResultRow Result, IReadOnlyList<ExamQuestionGradeDto>? Review, ExamScenarioView? Scenario = null);
public sealed record PracticeReportFile(byte[] Content, string FileName);
