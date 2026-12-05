namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record SealedPaperMetadataResponseModel(
    Guid VersionId,
    Guid PaperId,
    Guid ExamSubjectId,
    Guid SubjectId,
    Guid ExamTypeId,
    string Name,
    int VersionNumber,
    int QuestionCount,
    decimal TotalScore,
    string Status,
    DateTimeOffset SealedAt,
    DateTimeOffset? PublishedToPoolAt,
    string ETag,
    Guid SemesterId,
    int DurationMinutes,
    decimal PassScore,
    bool CameraRequired,
    string ScoringPolicy
);
public sealed record SealedPaperPreviewResponseModel(
    Guid VersionId,
    Guid PaperId,
    int DurationMinutes,
    decimal PassScore,
    IReadOnlyList<ExamQuestionResponseModel> Questions,
    string? Instructions = null,
    ExamScenarioResponseModel? Scenario = null
);
