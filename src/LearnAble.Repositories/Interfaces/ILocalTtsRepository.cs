using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ILocalTtsRepository
{
    IQueryable<MaterialSlide> Slides { get; }
    IQueryable<SlideAudio> Audio { get; }
    IQueryable<TtsGenerationJob> Jobs { get; }
    IQueryable<TtsAgentRegistration> Agents { get; }
    IQueryable<Question> Questions { get; }
    IQueryable<QuestionAudioGeneration> QuestionJobs { get; }
    IQueryable<QuestionAudio> QuestionAudio { get; }
    IQueryable<QuestionOptionAudio> OptionAudio { get; }
    IQueryable<ExamPaperScenarioAudioGeneration> ScenarioJobs { get; }
    IQueryable<ExamPaperScenarioAudio> ScenarioAudio { get; }
    Task RefreshScenarioAsync(ExamPaperScenarioAudioGeneration job, bool lockPaper, CancellationToken ct);
    Task<TtsAgentRegistration?> AuthenticateAsync(string tokenHash, DateTimeOffset now, CancellationToken ct);
    void Add<T>(T entity) where T : class;
    Task SaveAsync(CancellationToken ct);
    Task<T> LockedAsync<T>(Guid lecturerId, Func<Task<T>> action, CancellationToken ct);
}
