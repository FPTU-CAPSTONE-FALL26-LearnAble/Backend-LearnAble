using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionAudioGenerationService
{
    Task<AudioGenerationSummaryDto> GetSummaryAsync(AudioGenerationQuery query, CancellationToken ct);
    Task<QuestionAudioGenerationDto> GetQuestionAsync(Guid questionId, CancellationToken ct);
    Task<AudioGenerationRetryResultDto> RetryAsync(AudioGenerationRetryRequest request, CancellationToken ct);
}
