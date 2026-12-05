using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamPaperScenarioRepository
{
    Task<ExamPaper?> PaperAsync(Guid id, CancellationToken ct);
    Task<ExamPaperScenarioAudio?> AudioAsync(Guid id, CancellationToken ct);
    Task<ExamPaperScenarioAudioGeneration?> JobAsync(Guid id, CancellationToken ct);
    void Add(ExamPaperScenarioAudio audio);
    void Add(ExamPaperScenarioAudioGeneration job);
    Task SaveAsync(CancellationToken ct);
}
