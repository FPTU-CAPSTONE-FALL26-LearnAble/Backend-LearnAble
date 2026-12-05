namespace LearnAble.BE.Services.DTOs;
public sealed record SealedPaperMetadata(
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
    uint Revision,
    Guid SemesterId,
    int DurationMinutes,
    decimal PassScore,
    bool CameraRequired,
    string ScoringPolicy
);
public sealed record SealedPaperQuestion(
    Guid ExamQuestionId,
    int DisplayOrder,
    decimal MaxScore,
    FrozenQuestion Snapshot
);
public sealed record SealedPaperContent(
    int FormatVersion,
    Guid VersionId,
    Guid UniversityId,
    Guid PaperId,
    int DurationMinutes,
    decimal PassScore,
    Enums.ExamScoringPolicy ScoringPolicy,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    string? Instructions,
    IReadOnlyList<SealedPaperQuestion> Questions,
    ExamScenarioSnapshot? Scenario = null
);
