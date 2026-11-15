using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;

public sealed class ProctoringMaintenanceService : IProctoringMaintenanceService
{
    private readonly IProctoringMaintenanceRepository _repository;
    private readonly IProctoringRecordingStorage _storage;
    private readonly TimeProvider _time;
    private readonly ILogger<ProctoringMaintenanceService> _logger;

    public ProctoringMaintenanceService(IProctoringMaintenanceRepository repository, IProctoringRecordingStorage storage,
        TimeProvider time, ILogger<ProctoringMaintenanceService> logger)
    {
        _repository = repository;
        _storage = storage;
        _time = time;
        _logger = logger;
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var ids = await _repository.GetDueRecordingsAsync(_time.GetUtcNow(), 50, cancellationToken);
        foreach (var id in ids)
        {
            _repository.ClearTracking();
            try
            {
                await MaintainAsync(id, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Keep failures scoped to one recording; the next timer pass retries without exposing storage URLs or credentials.
                _logger.LogWarning("Proctoring maintenance for {RecordingId} failed ({ErrorType}); it will retry.", id, exception.GetType().Name);
            }
        }
    }

    private async Task MaintainAsync(Guid recordingId, CancellationToken cancellationToken)
    {
        var initial = await _repository.GetRecordingAsync(recordingId, cancellationToken);
        if (initial is null)
        {
            return;
        }
        await using var transaction = await _repository.BeginRecordingAsync(recordingId, false, cancellationToken);
        var recording = await _repository.GetRecordingAsync(recordingId, cancellationToken);
        if (recording is null || recording.Status == ProctoringRecordingStatus.Deleted)
        {
            return;
        }
        var attempt = await _repository.GetAttemptAsync(recording.AttemptId, cancellationToken);
        if (attempt is null)
        {
            return;
        }
        var now = _time.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % 10));
        var expired = now >= recording.ExpiresAt;
        var uploadClosed = now >= ProctoringRecordingService.UploadDeadline(attempt);
        var segments = await _repository.GetSegmentsAsync(recordingId, cancellationToken);
        var changed = false;
        foreach (var segment in segments)
        {
            if (expired)
            {
                await _storage.DeleteAllVersionsAsync(new ProctoringStoredObject(recording.StorageBucket, segment.ObjectKey), cancellationToken);
                await _storage.DeleteAllVersionsAsync(new ProctoringStoredObject(recording.StorageBucket, segment.UploadObjectKey), cancellationToken);
                segment.Status = ProctoringSegmentStatus.Deleted;
                segment.DeletedAt = now;
                segment.UploadDeletedAt = now;
                segment.Revision = Guid.NewGuid();
                changed = true;
            }
            else if (segment.UploadDeletedAt is null && now >= segment.UploadUrlExpiresAt.AddMinutes(1) &&
                (uploadClosed || segment.Status == ProctoringSegmentStatus.Ready))
            {
                await _storage.DeleteAllVersionsAsync(new ProctoringStoredObject(recording.StorageBucket, segment.UploadObjectKey), cancellationToken);
                // A failed database commit can leave a promoted object; its preallocated key remains discoverable for cleanup.
                if (uploadClosed && segment.Status != ProctoringSegmentStatus.Ready)
                {
                    await _storage.DeleteAllVersionsAsync(new ProctoringStoredObject(recording.StorageBucket, segment.ObjectKey), cancellationToken);
                }
                segment.UploadDeletedAt = now;
                segment.Revision = Guid.NewGuid();
                changed = true;
            }
        }
        var status = expired ? ProctoringRecordingStatus.Deleted : ProctoringRecordingService.EffectiveStatus(recording, attempt, segments, now);
        if (recording.Status != status || changed)
        {
            recording.Status = status;
            recording.Revision = Guid.NewGuid();
            if (expired)
            {
                recording.DeletedAt = now;
            }
            await _repository.SaveChangesAsync(cancellationToken);
        }
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        if (expired)
        {
            _logger.LogInformation("Proctoring recording {RecordingId} expired; stored objects were deleted.", recordingId);
        }
    }
}
