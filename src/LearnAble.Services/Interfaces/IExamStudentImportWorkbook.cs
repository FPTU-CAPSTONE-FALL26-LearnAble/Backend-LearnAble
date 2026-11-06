using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamStudentImportWorkbook
{
    ExamStudentImportFile CreateTemplate();
    Task<ExamStudentImportDocument> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken);
}
