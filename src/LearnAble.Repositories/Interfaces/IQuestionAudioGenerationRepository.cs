using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

/// <summary>University-scoped access used by HTTP requests (question authoring, progress and retry).</summary>
public interface IQuestionAudioGenerationRepository : IGenericRepository<QuestionAudioGeneration>
{
    Task<QuestionAudioGeneration?> GetSegmentAsync(Guid questionId, Guid? optionId, CancellationToken ct);
    Task<QuestionAudioGeneration?> GetCodingSegmentAsync(Guid questionId, string segment, CancellationToken ct);
    Task<List<AudioSegmentData>> GetSegmentsAsync(AudioSegmentFilter filter, CancellationToken ct);
    Task<List<QuestionAudioGeneration>> GetTrackedAsync(IReadOnlyCollection<Guid> generationIds, CancellationToken ct);
    Task<bool> QuestionExistsAsync(Guid questionId, CancellationToken ct);
}

/// <summary>
/// Background-worker access. It works across universities with a context that has no request scope,
/// and must only change TTS state and the audio of the segment that owns it.
/// </summary>
public interface IAudioGenerationJobRepository
{
    Task<List<Guid>> GetDueIdsAsync(DateTimeOffset now, int take, CancellationToken ct);
    Task<AudioGenerationWorkItem?> GetWorkItemAsync(Guid generationId, CancellationToken ct);
    void AddAudio(QuestionAudio audio);
    void AddAudio(QuestionOptionAudio audio);
    Task SaveChangesAsync(CancellationToken ct);
}
