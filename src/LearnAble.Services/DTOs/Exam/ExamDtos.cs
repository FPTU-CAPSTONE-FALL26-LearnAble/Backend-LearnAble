using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record ExamTypeRequest(
    string Code,
    string Name,
    string? Description = null,
    bool IsActive = true
);
public record ExamTypeDto(
    Guid ExamTypeId,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    Guid UniversityId = default
);
public record ExamSubjectRequest(
    Guid SubjectId,
    Guid ExamTypeId,
    Guid SemesterId,
    string Name,
    string? Instructions = null,
    int DurationMinutes = 60,
    decimal PassScore = 0,
    bool ShuffleQuestions = false,
    bool ShuffleOptions = false,
    ExamScoringPolicy ScoringPolicy = ExamScoringPolicy.AllOrNothing,
    bool CameraRequired = false,
    CameraUnavailablePolicy CameraUnavailablePolicy = CameraUnavailablePolicy.Block,
    string Purpose = "Official"
);
public record ExamSubjectDto(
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
    uint Revision,
    bool RequiresSealing = false,
    string Purpose = "Legacy"
);
public record ExamPaperRequest(string PaperCode, string Name, string? Scenario = null, string? Instructions = null, bool? PreserveQuestionOrder = null);
public record ExamQuestionSelection(Guid QuestionId, decimal? MaxScore = null);
public record SetExamQuestionsRequest(List<ExamQuestionSelection> Questions);
public record ExamPaperDto(
    Guid ExamPaperId,
    Guid ExamSubjectId,
    string PaperCode,
    string Name,
    int Version,
    ExamPaperStatus Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt,
    decimal TotalScore,
    IReadOnlyList<ExamQuestionDto> Questions,
    uint Revision,
    string? Scenario = null, string? Instructions = null, bool PreserveQuestionOrder = false
);
public record ExamQuestionDto(
    Guid ExamQuestionId,
    Guid QuestionId,
    int DisplayOrder,
    decimal MaxScore,
    FrozenQuestion Snapshot
);
public record AvailableExamQuestion(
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
public record ExamAsset(
    string Bucket,
    string ObjectKey,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string? ContentSha256,
    string? StorageVersionId = null
);
public record ExamAudio(
    string Bucket, string ObjectKey, string OriginalFileName, string ContentType, long SizeBytes,
    string? ContentSha256, string? StorageVersionId = null
) : ExamAsset(Bucket, ObjectKey, OriginalFileName, ContentType, SizeBytes, ContentSha256, StorageVersionId);
public record ExamImage(Guid ImageId, string Description, int DisplayOrder, int Width, int Height, ExamAsset Asset);
public record ExamImageView(Guid ImageId, string Description, int DisplayOrder, int Width, int Height,
    string ContentType, string Url, DateTimeOffset ExpiresAt);
public record FrozenOption(
    Guid OptionId,
    string Content,
    bool IsCorrect,
    int OriginalDisplayOrder,
    ExamAudio Audio
);
public record FrozenQuestion(
    int SchemaVersion,
    DateTimeOffset CapturedAt,
    Guid QuestionId,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? ReferenceAnswer,
    string? GradingCriteria,
    int? MaxWords,
    ExamAudio Audio,
    IReadOnlyList<FrozenOption> Options,
    Guid? ExamTypeId = null,
    IReadOnlyList<ExamImage>? Images = null,
    string? AnswerFormat = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Coding.CodingQuestionDefinition? Coding = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ExamAudio? CodingInputAudio = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ExamAudio? CodingOutputAudio = null,
    QuestionPurpose Purpose = QuestionPurpose.Official
);
public record PreviewAudio(string Url, DateTimeOffset ExpiresAt);
public record PreviewOption(
    Guid OptionId,
    string Label,
    string Content,
    bool IsCorrect,
    PreviewAudio Audio
);
public record PreviewQuestion(
    Guid ExamQuestionId,
    int DisplayOrder,
    decimal MaxScore,
    FrozenQuestion Snapshot,
    PreviewAudio Audio,
    IReadOnlyList<PreviewOption> Options,
    IReadOnlyList<ExamImageView>? Images = null
);
public record ExamPreview(
    Guid ExamPaperId,
    int Version,
    int DurationMinutes,
    decimal TotalScore,
    string? Instructions,
    IReadOnlyList<PreviewQuestion> Questions,
    string Message,
    ExamScenarioView? Scenario = null
);
public class ExamListQuery
{
    public Guid? SubjectId { get; set; }
    public Guid? SemesterId { get; set; }
    public Guid? ExamTypeId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }

    private int _page = 1, _size = 20;
    public int PageNumber { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _size; set => _size = Math.Clamp(value, 1, 100); }
}

public class AvailableQuestionQuery
{
    public string? Search { get; set; }

    private int _page = 1, _size = 20;
    public int PageNumber { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _size; set => _size = Math.Clamp(value, 1, 100); }
    public Guid? TopicId { get; set; }
    public QuestionType? QuestionType { get; set; }
    public QuestionDifficulty? Difficulty { get; set; }
    public bool EligibleOnly { get; set; } = true;
}
