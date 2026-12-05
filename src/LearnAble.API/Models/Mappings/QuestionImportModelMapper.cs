using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class QuestionImportModelMapper
{
    public static QuestionImportRequest ToServiceDto(this QuestionImportRequestModel model, Guid subjectId, Guid actorId)
    {
        return new QuestionImportRequest(subjectId, actorId, model.ExpectedFileSha256,
            model.AcknowledgeWarnings, model.ExpectedWarningFingerprint, model.ExamPaperId, model.ExpectedPaperRevision);
    }

    public static QuestionImportResponseModel ToResponseModel(this QuestionImportResultDto result)
    {
        return new QuestionImportResponseModel(result.SubjectId, result.ImportedQuestions, result.ImportedOptions,
            result.Status, result.Items.Select(item => new QuestionImportItemResponseModel(item.ExcelRowNumber, item.QuestionId, item.OptionCount)).ToList());
    }

    public static QuestionImportValidationResponseModel ToResponseModel(this QuestionImportValidationDto result)
    {
        var rows = result.Rows.Select(row => new QuestionImportRowResponseModel(row.RowNumber, row.Topic, row.TopicId,
            row.ExamType, row.ExamTypeId, row.Content, row.QuestionType, row.Difficulty, row.DefaultScore,
            row.Options.Select(option => new QuestionImportOptionResponseModel(option.Letter, option.Content, option.IsCorrect)).ToList(),
            row.ReferenceAnswer, row.GradingCriteria, row.MaxWords, row.AnswerFormat,
            row.Coding is { } coding ? new QuestionImportCodingPreviewResponseModel(
                coding.StarterCodes!.Keys.Order(StringComparer.Ordinal).ToList(),
                coding.TestCases.Count(test => test.IsPublic), coding.TestCases.Count(test => !test.IsPublic)) : null)).ToList();
        return new QuestionImportValidationResponseModel(result.TemplateVersion, result.FileSha256, result.SubjectId,
            result.TotalRows, result.ValidRows, result.InvalidRows, result.CanImport, result.RequiresWarningAcknowledgement,
            rows, result.Errors.Select(MapIssue).ToList(), result.Warnings.Select(MapIssue).ToList(), result.WarningFingerprint, result.Scenario, result.Instructions, result.PaperRevision, result.Purpose);
    }

    private static QuestionImportIssueResponseModel MapIssue(QuestionImportIssue issue)
    {
        return new QuestionImportIssueResponseModel(issue.RowNumber, issue.Column, issue.Code, issue.Message, issue.Sheet);
    }
}
