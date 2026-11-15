using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ProctoringRecordingService
{
    private async Task<(ProctoringStoredObject Source, DateTimeOffset ExpiresAt)> PlaybackSourceAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        var (recording, attempt) = await AuthorizeRecordingAsync(recordingId, false, true, cancellationToken);
        Require(recording.Status != ProctoringRecordingStatus.Deleted && Now() < recording.ExpiresAt,
            "RECORDING_EXPIRED", "The recording has expired.", ProctoringError.Gone);
        var segment = (await _repository.GetSegmentsAsync(recordingId, cancellationToken)).SingleOrDefault(item => item.SequenceNumber == sequenceNumber) ?? throw Missing();
        Require(segment.Status == ProctoringSegmentStatus.Ready, "RECORDING_NOT_READY", "This segment has not been verified.");
        Audit(attempt, recordingId, "AccessProctoringPlayback", new { sequenceNumber });
        await _repository.SaveChangesAsync(cancellationToken);
        var expiresAt = Now().AddSeconds(_settings.PlaybackUrlLifetimeSeconds);
        if (expiresAt > recording.ExpiresAt)
        {
            expiresAt = recording.ExpiresAt;
        }
        return (new ProctoringStoredObject(recording.StorageBucket, segment.ObjectKey, segment.StorageVersionId), expiresAt);
    }

    public Task<ProctoringPlaybackDto> PlaybackAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var playback = await PlaybackSourceAsync(recordingId, sequenceNumber, cancellationToken);
            var url = await _storage.GetReadUrlAsync(playback.Source, playback.ExpiresAt,
                $"/api/v1/proctoring-recordings/{recordingId}/segments/{sequenceNumber}/content", cancellationToken);
            return new ProctoringPlaybackDto(url, playback.ExpiresAt, _storage.IsLocal);
        });
    }

    public Task<ProctoringLocalContentDto> ReadLocalAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(_storage.IsLocal, "LOCAL_PLAYBACK_UNAVAILABLE", "Use the playback URL for this server.", ProctoringError.NotFound);
            var playback = await PlaybackSourceAsync(recordingId, sequenceNumber, cancellationToken);
            var content = await _storage.OpenAsync(playback.Source, cancellationToken) ?? throw Missing();
            return new ProctoringLocalContentDto(content.Content, content.SizeBytes, content.ContentType);
        });
    }
}
