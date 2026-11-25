using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ILocalTtsService
{
    TtsOptionsDto Options();
    Task<IReadOnlyList<TtsQuestionJobDto>> GenerateQuestionAsync(Guid questionId, TtsQuestionGenerateDto request, CancellationToken ct);
    Task<IReadOnlyList<TtsPageDto>> PagesAsync(Guid materialId, CancellationToken ct);
    Task EditAsync(Guid slideId, string text, CancellationToken ct);
    Task<TtsJobDto> GenerateAsync(Guid slideId, TtsGenerateDto request, CancellationToken ct);
    Task<TtsBatchDto> GenerateAllAsync(Guid materialId, Guid batchKey, Guid[]? slideIds, string voiceId, decimal speed, CancellationToken ct);
    Task<TtsJobDto> JobAsync(Guid jobId, CancellationToken ct);
    Task<TtsBatchDto> BatchAsync(Guid batchId, CancellationToken ct);
    Task CancelAsync(Guid jobId, CancellationToken ct);
    Task<IReadOnlyList<TtsAudioDto>> VersionsAsync(Guid slideId, CancellationToken ct);
    Task ApproveAsync(Guid slideId, Guid audioId, CancellationToken ct);
    Task<TtsLinkDto> PreviewAsync(Guid slideId, Guid audioId, CancellationToken ct);
    Task<IReadOnlyList<TtsStudentPageDto>> StudentPagesAsync(Guid materialId, CancellationToken ct);
    Task<TtsPlaybackDto> PublishedAsync(Guid slideId, CancellationToken ct);
    Task<TtsPairDto> RegisterAsync(string deviceName, string agentVersion, string modelVersion, string capabilities, CancellationToken ct);
    Task<IReadOnlyList<TtsDeviceDto>> DevicesAsync(CancellationToken ct);
    Task RevokeAsync(Guid agentId, CancellationToken ct);
    Task<TtsIdentityDto?> AuthenticateAsync(string token, CancellationToken ct);
    Task DeviceHeartbeatAsync(Guid agentId, string modelVersion, string capabilities, CancellationToken ct);
    Task<TtsClaimDto?> ClaimAsync(Guid agentId, CancellationToken ct);
    Task<TtsLeaseDto> RenewAsync(Guid agentId, Guid jobId, string leaseToken, CancellationToken ct);
    Task<TtsLinkDto> UploadAsync(Guid agentId, Guid jobId, string leaseToken, CancellationToken ct);
    Task CompleteAsync(Guid agentId, Guid jobId, string leaseToken, CancellationToken ct);
    Task FailAsync(Guid agentId, Guid jobId, string leaseToken, bool retryable, CancellationToken ct);
}
