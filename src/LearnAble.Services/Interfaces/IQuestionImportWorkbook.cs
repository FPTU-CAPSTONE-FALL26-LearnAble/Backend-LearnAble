using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionImportWorkbook
{
    QuestionImportFile CreateTemplate(QuestionImportTemplate template);
    Task<QuestionImportDocument> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken);
}
