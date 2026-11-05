namespace LearnAble.BE.Services.DTOs;

public sealed record ReviewExamResultRequest(bool Reviewed, string? Note);
public sealed record ExamResultReleaseDto(Guid ScheduleId, Guid Revision, DateTimeOffset ReleasedAt, Guid ReleasedBy, int SubmittedResults);
public sealed record StudentExamResultDto(Guid ScheduleId, Guid? AttemptId, string Status, decimal? AutoScore,
    decimal? ManualScore, decimal? TotalScore, decimal? MaxScore, decimal PassScore, bool? Passed, DateTimeOffset ReleasedAt, Guid ReleasedBy);
