using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ICurriculumImportService
{
    Task<CurriculumImportResult> ExecuteAsync(string fileName, Stream file, bool import, CancellationToken ct);
}
