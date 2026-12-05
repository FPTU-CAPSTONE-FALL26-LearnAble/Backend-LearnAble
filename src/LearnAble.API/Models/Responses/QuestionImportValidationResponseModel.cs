using LearnAble.BE.Services.Enums;
using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record QuestionImportIssueResponseModel(int? RowNumber, string Column, string Code, string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Sheet = null);
public sealed record QuestionImportOptionResponseModel(string Letter, string Content, bool IsCorrect);
public sealed record QuestionImportCodingPreviewResponseModel(IReadOnlyList<string> Languages, int PublicTestCount, int HiddenTestCount);
public sealed record QuestionImportRowResponseModel(int RowNumber, string Topic, Guid? TopicId, string ExamType,
    Guid? ExamTypeId, string Content, QuestionType? QuestionType, QuestionDifficulty? Difficulty, decimal? DefaultScore,
    IReadOnlyList<QuestionImportOptionResponseModel> Options, string? ReferenceAnswer, string? GradingCriteria, int? MaxWords, string? AnswerFormat = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] QuestionImportCodingPreviewResponseModel? Coding = null);
public sealed record QuestionImportValidationResponseModel(int TemplateVersion, string FileSha256, Guid SubjectId,
    int TotalRows, int ValidRows, int InvalidRows, bool CanImport, bool RequiresWarningAcknowledgement,
    IReadOnlyList<QuestionImportRowResponseModel> Rows, IReadOnlyList<QuestionImportIssueResponseModel> Errors,
    IReadOnlyList<QuestionImportIssueResponseModel> Warnings, string WarningFingerprint,
    string? Scenario = null, string? Instructions = null, uint? PaperRevision = null, QuestionPurpose Purpose = QuestionPurpose.Official);
