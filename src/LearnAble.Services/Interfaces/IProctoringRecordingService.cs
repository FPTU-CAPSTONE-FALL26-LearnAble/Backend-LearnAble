using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IProctoringRecordingService
{
    Task<ProctoringPolicyDto> GetPolicyAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<ProctoringConsentDto> ConsentAsync(Guid scheduleId, string policyVersion, bool accepted, CancellationToken cancellationToken);
    Task<ProctoringRecordingCreatedDto> CreateAsync(Guid attemptId, Guid clientRecordingId, CancellationToken cancellationToken);
    Task<ProctoringUploadDto> RegisterSegmentAsync(Guid recordingId, RegisterProctoringSegmentRequest request, CancellationToken cancellationToken);
    Task<ProctoringSegmentDto> CompleteSegmentAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken);
    Task<ProctoringRecordingDto> GetAsync(Guid recordingId, int page, int pageSize, CancellationToken cancellationToken);
    Task<ProctoringRecordingDto> CompleteAsync(Guid recordingId, int lastSequenceNumber, CancellationToken cancellationToken);
    Task<PagedResult<ProctoringRecordingDto>> ListAsync(Guid attemptId, int page, int pageSize, CancellationToken cancellationToken);
    Task<ProctoringPlaybackDto> PlaybackAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken);
    Task UploadLocalAsync(Guid recordingId, int sequenceNumber, Stream input, CancellationToken cancellationToken);
    Task<ProctoringLocalContentDto> ReadLocalAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken);
}

public interface IProctoringMediaVerifier
{
    Task<VerifiedProctoringMedia> VerifyAsync(Stream input, long expectedSize, string expectedSha256,
        long declaredDurationMs, CancellationToken cancellationToken);
}

public interface IProctoringMaintenanceService
{
    Task RunOnceAsync(CancellationToken cancellationToken);
}
