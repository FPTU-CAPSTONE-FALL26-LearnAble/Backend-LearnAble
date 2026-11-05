namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamResultReleaseResponseModel(Guid ScheduleId, Guid Revision, DateTimeOffset ReleasedAt, Guid ReleasedBy, int SubmittedResults);
public sealed record StudentExamResultResponseModel(Guid ScheduleId, Guid? AttemptId, string Status, decimal? AutoScore,
    decimal? ManualScore, decimal? TotalScore, decimal? MaxScore, decimal PassScore, bool? Passed, DateTimeOffset ReleasedAt, Guid ReleasedBy);
