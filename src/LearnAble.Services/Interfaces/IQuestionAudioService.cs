using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionAudioService
{
    Task<AudioUploadResult> UploadQuestionAsync(Guid questionId, string fileName, Stream data, CancellationToken ct);
    Task<AudioUploadResult> UploadOptionAsync(Guid optionId, string fileName, Stream data, CancellationToken ct);
    Task<AudioPlaybackDto> GetQuestionAsync(Guid questionId, CancellationToken ct);
    Task<AudioPlaybackDto> GetOptionAsync(Guid optionId, CancellationToken ct);
    Task RemoveQuestionAudioAsync(Guid questionId, CancellationToken ct = default);
    Task RemoveOptionAudioAsync(Guid optionId, CancellationToken ct = default);
}
