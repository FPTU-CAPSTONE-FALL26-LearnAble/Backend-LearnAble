using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;

public sealed record QuestionImportChoice(string Label, Guid Id);
public sealed record QuestionImportTemplate(Guid SubjectId, string SubjectCode, string SubjectName,
    IReadOnlyList<QuestionImportChoice> Topics, IReadOnlyList<QuestionImportChoice> ExamTypes,
    string? Scenario = null, string? Instructions = null, QuestionPurpose Purpose = QuestionPurpose.Official);
public sealed record QuestionImportFile(string FileName, byte[] Content);
public sealed record QuestionImportIssue(int? RowNumber, string Column, string Code, string Message, string? Sheet = null);
public sealed record QuestionImportRawRow(int RowNumber, IReadOnlyList<string> Cells);
public sealed record QuestionImportDocument(string FileSha256, Guid SubjectId, int TemplateVersion,
    IReadOnlyDictionary<string, Guid> Topics, IReadOnlyDictionary<string, Guid> ExamTypes,
    IReadOnlyList<QuestionImportRawRow> Rows, IReadOnlyList<QuestionImportIssue> Issues,
    IReadOnlyDictionary<string, IReadOnlyList<QuestionImportRawRow>>? CodingSheets = null,
    bool HasExamSheet = false, string? Scenario = null, string? Instructions = null, QuestionPurpose? Purpose = null);
public sealed record QuestionImportOptionDto(string Letter, string Content, bool IsCorrect);
public sealed record QuestionImportRowDto(int RowNumber, string Topic, Guid? TopicId, string ExamType, Guid? ExamTypeId,
    string Content, QuestionType? QuestionType, QuestionDifficulty? Difficulty, decimal? DefaultScore,
    IReadOnlyList<QuestionImportOptionDto> Options, string? ReferenceAnswer, string? GradingCriteria, int? MaxWords, string? AnswerFormat = null,
    LearnAble.BE.Services.Coding.CodingQuestionDefinition? Coding = null);
public sealed record QuestionImportValidationDto(int TemplateVersion, string FileSha256, Guid SubjectId,
    int TotalRows, int ValidRows, int InvalidRows, bool CanImport, bool RequiresWarningAcknowledgement,
    IReadOnlyList<QuestionImportRowDto> Rows, IReadOnlyList<QuestionImportIssue> Errors, IReadOnlyList<QuestionImportIssue> Warnings, string WarningFingerprint,
    string? Scenario = null, string? Instructions = null, uint? PaperRevision = null, QuestionPurpose Purpose = QuestionPurpose.Official);
public sealed record QuestionImportItemDto(int ExcelRowNumber, Guid QuestionId, int OptionCount);
public sealed record QuestionImportResultDto(Guid SubjectId, int ImportedQuestions, int ImportedOptions,
    QuestionStatus Status, IReadOnlyList<QuestionImportItemDto> Items);
