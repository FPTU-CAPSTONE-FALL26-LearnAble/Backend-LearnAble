using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;

public interface IExamPaperScenarioService
{
    Task QueueAsync(ExamPaper paper, CancellationToken ct);
    Task<ExamScenarioSnapshot> FreezeAsync(ExamPaper paper, CancellationToken ct);
    Task<ExamScenarioAudioDto> GetAudioAsync(Guid id, bool retry, CancellationToken ct, ScenarioAudioRetryDto? request = null);
}
