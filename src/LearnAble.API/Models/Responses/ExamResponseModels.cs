using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public record ExamTypeResponseModel(
    Guid ExamTypeId,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    Guid UniversityId = default
);
public record ExamSubjectResponseModel(
    Guid ExamSubjectId,
    Guid SubjectId,
    Guid ExamTypeId,
    Guid SemesterId,
    Guid CreatedBy,
    string Name,
    string? Instructions,
    int DurationMinutes,
    decimal PassScore,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    ExamScoringPolicy ScoringPolicy,
    bool CameraRequired,
    CameraUnavailablePolicy CameraUnavailablePolicy,
    int RecordingRetentionDays,
    int MaxAttempts,
    ExamSubjectStatus Status,
    DateTimeOffset? ResultsReleasedAt,
    Guid? ResultsReleasedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string ETag,
    bool RequiresSealing = false,
    string Purpose = "Legacy"
);
public record ExamPaperResponseModel(
    Guid ExamPaperId,
    Guid ExamSubjectId,
    string PaperCode,
    string Name,
    int Version,
    ExamPaperStatus Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt,
    decimal TotalScore,
    IReadOnlyList<ExamQuestionResponseModel> Questions,
    string ETag,
    string? Scenario = null, string? Instructions = null, bool PreserveQuestionOrder = false
);
public record ExamQuestionResponseModel(
    Guid ExamQuestionId,
    Guid QuestionId,
    int DisplayOrder,
    decimal MaxScore,
    FrozenQuestionResponseModel Snapshot
);
public record AvailableExamQuestionResponseModel(
    Guid QuestionId,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    decimal DefaultScore,
    bool Eligible,
    IReadOnlyList<string> Reasons,
    Guid ExamTypeId = default,
    string? AnswerFormat = null
);
public record ExamAudioResponseModel(
    string Bucket,
    string ObjectKey,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string? ContentSha256
);
public record FrozenOptionResponseModel(
    Guid OptionId,
    string Content,
    bool IsCorrect,
    int OriginalDisplayOrder,
    ExamAudioResponseModel Audio
);
public record FrozenQuestionResponseModel(
    int SchemaVersion,
    DateTimeOffset CapturedAt,
    Guid QuestionId,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? ReferenceAnswer,
    string? GradingCriteria,
    int? MaxWords,
    ExamAudioResponseModel Audio,
    IReadOnlyList<FrozenOptionResponseModel> Options,
    Guid? ExamTypeId = null,
    IReadOnlyList<SnapshotImageResponseModel>? Images = null,
    string? AnswerFormat = null
);
public sealed record SnapshotImageResponseModel(Guid ImageId, string Description, int DisplayOrder, int Width, int Height, string ContentType);
public sealed record ExamImageViewResponseModel(Guid ImageId, string Description, int DisplayOrder, int Width, int Height, string ContentType, string Url, DateTimeOffset ExpiresAt);
public record PreviewAudioResponseModel(string Url, DateTimeOffset ExpiresAt);
public record PreviewOptionResponseModel(
    Guid OptionId,
    string Label,
    string Content,
    bool IsCorrect,
    PreviewAudioResponseModel Audio
);
public record PreviewQuestionResponseModel(
    Guid ExamQuestionId,
    int DisplayOrder,
    decimal MaxScore,
    FrozenQuestionResponseModel Snapshot,
    PreviewAudioResponseModel Audio,
    IReadOnlyList<PreviewOptionResponseModel> Options,
    IReadOnlyList<ExamImageViewResponseModel>? Images = null
);
public record ExamPreviewResponseModel(
    Guid ExamPaperId,
    int Version,
    int DurationMinutes,
    decimal TotalScore,
    string? Instructions,
    IReadOnlyList<PreviewQuestionResponseModel> Questions,
    string Message,
    ExamScenarioResponseModel? Scenario = null
);
