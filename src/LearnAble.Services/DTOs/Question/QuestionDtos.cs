using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record QuestionDto(
    Guid QuestionId,
    Guid TopicId,
    Guid CreatedBy,
    UserRole CreatorRole,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? AudioHintText,
    decimal DefaultScore,
    QuestionSourceType SourceType,
    QuestionStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<QuestionOptionDto> Options,
    string? ReferenceAnswer = null,
    string? GradingCriteria = null,
    int? MaxWords = null,
    Guid ExamTypeId = default,
    string? ExamTypeCode = null,
    string? ExamTypeName = null
);
public record CreateQuestionRequest(
    Guid TopicId,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? AudioHintText,
    decimal DefaultScore,
    QuestionSourceType SourceType,
    Guid CreatedBy,
    UserRole CreatorRole,
    string? ReferenceAnswer = null,
    string? GradingCriteria = null,
    int? MaxWords = null,
    Guid ExamTypeId = default
);
public record UpdateQuestionRequest(
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? AudioHintText,
    decimal DefaultScore,
    string? ReferenceAnswer = null,
    string? GradingCriteria = null,
    int? MaxWords = null,
    Guid ExamTypeId = default
);
