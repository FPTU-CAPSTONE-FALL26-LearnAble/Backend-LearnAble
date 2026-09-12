using LearnAble.BE.Repositories.Enums;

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
    IReadOnlyList<QuestionOptionDto> Options);

public record CreateQuestionRequest(
    Guid TopicId,
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? AudioHintText,
    decimal DefaultScore,
    QuestionSourceType SourceType,
    Guid CreatedBy,
    UserRole CreatorRole);

public record UpdateQuestionRequest(
    string Content,
    QuestionType QuestionType,
    QuestionDifficulty Difficulty,
    string? AudioHintText,
    decimal DefaultScore);
