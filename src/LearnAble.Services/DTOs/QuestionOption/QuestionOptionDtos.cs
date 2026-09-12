namespace LearnAble.BE.Services.DTOs;

public record QuestionOptionDto(
    Guid OptionId,
    Guid QuestionId,
    string Content,
    bool IsCorrect,
    short DisplayOrder,
    DateTimeOffset CreatedAt);

public record CreateQuestionOptionRequest(
    Guid QuestionId,
    string Content,
    bool IsCorrect,
    short DisplayOrder);

public record UpdateQuestionOptionRequest(
    string Content,
    bool IsCorrect,
    short DisplayOrder);
