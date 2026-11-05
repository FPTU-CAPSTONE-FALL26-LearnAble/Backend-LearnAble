using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record QuestionImportItemResponseModel(int ExcelRowNumber, Guid QuestionId, int OptionCount);
public sealed record QuestionImportResponseModel(Guid SubjectId, int ImportedQuestions, int ImportedOptions,
    QuestionStatus Status, IReadOnlyList<QuestionImportItemResponseModel> Items);
