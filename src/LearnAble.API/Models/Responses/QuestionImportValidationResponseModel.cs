using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record QuestionImportIssueResponseModel(int? RowNumber, string Column, string Code, string Message);
public sealed record QuestionImportOptionResponseModel(string Letter, string Content, bool IsCorrect);
public sealed record QuestionImportRowResponseModel(int RowNumber, string Topic, Guid? TopicId, string ExamType,
    Guid? ExamTypeId, string Content, QuestionType? QuestionType, QuestionDifficulty? Difficulty, decimal? DefaultScore,
    IReadOnlyList<QuestionImportOptionResponseModel> Options, string? ReferenceAnswer, string? GradingCriteria, int? MaxWords, string? AnswerFormat = null);
public sealed record QuestionImportValidationResponseModel(int TemplateVersion, string FileSha256, Guid SubjectId,
    int TotalRows, int ValidRows, int InvalidRows, bool CanImport, bool RequiresWarningAcknowledgement,
    IReadOnlyList<QuestionImportRowResponseModel> Rows, IReadOnlyList<QuestionImportIssueResponseModel> Errors,
    IReadOnlyList<QuestionImportIssueResponseModel> Warnings, string WarningFingerprint);
