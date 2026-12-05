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
    decimal DefaultScore,
    QuestionStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<QuestionOptionDto> Options,
    string? ReferenceAnswer = null,
    string? GradingCriteria = null,
    int? MaxWords = null,
    Guid ExamTypeId = default,
    string? ExamTypeCode = null,
    string? ExamTypeName = null,
    int ImageCount = 0,
    string? AnswerFormat = null,
    QuestionPurpose Purpose = QuestionPurpose.Official
);
public record CreateQuestionRequest(
    Guid TopicId,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    decimal DefaultScore,
    Guid CreatedBy,
    UserRole CreatorRole,
    string? ReferenceAnswer = null,
    string? GradingCriteria = null,
    int? MaxWords = null,
    Guid ExamTypeId = default,
    string? AnswerFormat = null,
    QuestionPurpose Purpose = QuestionPurpose.Official
);
public record UpdateQuestionRequest(
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    decimal DefaultScore,
    string? ReferenceAnswer = null,
    string? GradingCriteria = null,
    int? MaxWords = null,
    Guid ExamTypeId = default,
    string? AnswerFormat = null,
    QuestionPurpose? Purpose = null
);
