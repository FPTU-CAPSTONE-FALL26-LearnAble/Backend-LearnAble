using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;
public record QuestionBankFilter(
    Guid SubjectId,
    Guid ExamTypeId,
    Guid? TopicId,
    QuestionType? QuestionType,
    QuestionDifficulty? Difficulty,
    string? Search,
    QuestionPurpose Purpose = QuestionPurpose.Official
);
