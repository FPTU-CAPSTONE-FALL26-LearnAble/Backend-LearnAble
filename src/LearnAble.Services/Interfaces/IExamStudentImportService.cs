using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamStudentImportService
{
    Task<ExamStudentImportFile> GetTemplateAsync(Guid examSubjectId, Guid actorId, CancellationToken cancellationToken);
    Task<ExamStudentImportValidationDto> ValidateAsync(Guid examSubjectId, Guid actorId, string fileName, Stream input, CancellationToken cancellationToken);
}
