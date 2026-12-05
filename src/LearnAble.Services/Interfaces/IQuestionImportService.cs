using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionImportService
{
    Task<QuestionImportFile> GetTemplateAsync(Guid subjectId, CancellationToken cancellationToken, Guid? examPaperId = null, LearnAble.BE.Services.Enums.QuestionPurpose? purpose = null);
    Task<QuestionImportValidationDto> ValidateAsync(Guid subjectId, string fileName, Stream input, CancellationToken cancellationToken, Guid? examPaperId = null);
    Task<QuestionImportResultDto> ImportAsync(QuestionImportRequest request, string fileName, Stream input, CancellationToken cancellationToken);
}
