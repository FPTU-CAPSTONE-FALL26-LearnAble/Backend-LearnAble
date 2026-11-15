using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamInvigilatorImportWorkbook
{
    ExamInvigilatorImportFile CreateTemplate();
    Task<ExamInvigilatorImportDocument> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken);
}
