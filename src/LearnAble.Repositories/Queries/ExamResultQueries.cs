using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed record GradingAttemptData(ExamAttempt Attempt, List<AttemptQuestionSnapshot> Questions, List<AttemptAnswer> Answers, ExamResult? Result);
public sealed record ExamGradebookRow(Guid EnrollmentId, Guid StudentId, string UserCode, string FullName,
    Guid? AttemptId, ExamAttemptStatus? AttemptStatus, decimal? AutoScore, decimal? ManualScore, decimal? TotalScore,
    decimal? MaxScore, ExamGradingStatus? GradingStatus, Guid? LecturerId, DateTimeOffset? ReviewedAt, Guid? ReviewedBy);
public sealed record ExamResultReadiness(int Registered, int Absent, int Active, int Submitted, int Ungraded, int NeedsManual);
