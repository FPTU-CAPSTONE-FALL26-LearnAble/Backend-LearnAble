using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ProctoringRecordingService
{
    public Task<ProctoringUploadDto> RegisterSegmentAsync(Guid recordingId, RegisterProctoringSegmentRequest request, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var validSequence = request.SequenceNumber >= 1 && request.SequenceNumber <= _settings.MaxSegmentsPerRecording;
            var validFile = request.ContentType == "video/mp4" && request.SizeBytes > 0 && request.SizeBytes <= _settings.MaxSegmentSizeBytes;
            var validChecksum = request.Sha256 is { Length: 64 } && request.Sha256.All(Uri.IsHexDigit);
            var validOffset = request.StartedOffsetMs >= 0 && request.StartedOffsetMs <= 7L * 24 * 60 * 60 * 1000;
            var validDuration = request.DurationMs > 0 && request.DurationMs <= _settings.MaxSegmentDurationSeconds * 1000L;
            Require(validSequence && validFile && validChecksum && validOffset && validDuration,
                "INVALID_SEGMENT", "Supply a valid segment sequence, MP4 content type, size, SHA-256, offset and duration.", ProctoringError.InvalidRequest);
            var initial = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            await using var transaction = await _repository.BeginRecordingAsync(recordingId, true, cancellationToken);
            var (recording, attempt) = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            RequireUploadWindow(recording, attempt);
            Require(recording.LastSequenceNumber is null || request.SequenceNumber <= recording.LastSequenceNumber,
                "RECORDING_FINALIZED", "The recording's final segment number has already been declared.");
            var captureEnd = Now() < attempt.DeadlineAt ? Now() : attempt.DeadlineAt;
            if (attempt.SubmittedAt.HasValue && attempt.SubmittedAt.Value < captureEnd)
            {
                captureEnd = attempt.SubmittedAt.Value;
            }
            if (attempt.Status == ExamAttemptStatus.Cancelled && attempt.FinalizedAt.HasValue && attempt.FinalizedAt.Value < captureEnd)
            {
                captureEnd = attempt.FinalizedAt.Value;
            }
            Require(request.StartedOffsetMs + request.DurationMs <= (captureEnd - recording.StartedAt).TotalMilliseconds + 2000,
                "INVALID_CAPTURE_WINDOW", "The segment falls outside the recording's allowed capture window.");
            var segments = await _repository.GetSegmentsAsync(recordingId, cancellationToken);
            var checksum = request.Sha256.ToLowerInvariant();
            var segment = segments.SingleOrDefault(item => item.SequenceNumber == request.SequenceNumber);
            if (segment is not null)
            {
                Require(segment.ExpectedSizeBytes == request.SizeBytes && segment.ChecksumSha256 == checksum &&
                    segment.ContentType == request.ContentType && segment.StartedOffsetMs == request.StartedOffsetMs && segment.DurationMs == request.DurationMs,
                    "SEGMENT_SEQUENCE_REUSED", "This sequence number was registered with different video metadata.");
                if (segment.Status == ProctoringSegmentStatus.Ready)
                {
                    return new ProctoringUploadDto(recordingId, segment.SequenceNumber, "Ready", null, "PUT", [], false, null);
                }
            }
            else
            {
                Require(await _repository.GetReservedBytesAsync(attempt.AttemptId, cancellationToken) + request.SizeBytes <= _settings.MaxAttemptSizeBytes,
                    "RECORDING_SIZE_LIMIT", "This attempt has reached its recording size limit.");
                Require(!segments.Any(item => item.StartedOffsetMs < request.StartedOffsetMs + request.DurationMs &&
                    request.StartedOffsetMs < item.StartedOffsetMs + item.DurationMs),
                    "SEGMENT_TIME_OVERLAP", "The segment overlaps another registered segment.");
                segment = new ProctoringRecordingSegment
                {
                    RecordingId = recordingId,
                    SequenceNumber = request.SequenceNumber,
                    ContentType = request.ContentType,
                    ExpectedSizeBytes = request.SizeBytes,
                    ChecksumSha256 = checksum,
                    StartedOffsetMs = request.StartedOffsetMs,
                    DurationMs = request.DurationMs,
                    CreatedAt = Now()
                };
                var path = $"{recording.StoragePrefix}/{recording.UniversityId:N}/{attempt.AttemptId:N}/{recordingId:N}";
                segment.UploadObjectKey = $"{path}/uploads/{segment.SegmentId:N}.mp4";
                segment.ObjectKey = $"{path}/verified/{segment.SegmentId:N}.mp4";
                _repository.AddSegment(segment);
                Audit(attempt, recordingId, "RegisterProctoringSegment", new { segment.SequenceNumber, segment.ExpectedSizeBytes });
            }
            var expiresAt = Now().AddSeconds(_settings.UploadUrlLifetimeSeconds);
            if (expiresAt > UploadDeadline(attempt))
            {
                expiresAt = UploadDeadline(attempt);
            }
            // Preserve the longest outstanding URL lifetime, so cleanup never races a previously signed URL.
            if (expiresAt > segment.UploadUrlExpiresAt)
            {
                segment.UploadUrlExpiresAt = expiresAt;
            }
            segment.UploadDeletedAt = null;
            segment.Revision = Guid.NewGuid();
            var ticket = await _storage.CreateUploadTicketAsync(new ProctoringStoredObject(recording.StorageBucket, segment.UploadObjectKey),
                segment.ExpectedSizeBytes, segment.ChecksumSha256, expiresAt,
                $"/api/v1/proctoring-recordings/{recordingId}/segments/{segment.SequenceNumber}/content", cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return new ProctoringUploadDto(recordingId, segment.SequenceNumber, segment.Status.ToString(), ticket.Url,
                ticket.Method, ticket.RequiredHeaders, ticket.RequiresAuthentication, expiresAt);
        });
    }

    public Task<ProctoringSegmentDto> CompleteSegmentAsync(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var initial = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            var segment = (await _repository.GetSegmentsAsync(recordingId, cancellationToken))
                .SingleOrDefault(item => item.SequenceNumber == sequenceNumber) ?? throw Missing();
            if (segment.Status == ProctoringSegmentStatus.Ready)
            {
                return MapSegment(segment);
            }
            RequireUploadWindow(initial.Recording, initial.Attempt);
            using var uploaded = await _storage.OpenAsync(new ProctoringStoredObject(initial.Recording.StorageBucket, segment.UploadObjectKey), cancellationToken);
            Require(uploaded is not null, "UPLOAD_NOT_FOUND", "Upload the segment before completing it.");
            VerifiedProctoringMedia? verified = null;
            ProctoringException? validationFailure = null;
            try
            {
                Require(uploaded!.SizeBytes == segment.ExpectedSizeBytes && uploaded.ContentType.Split(';')[0].Trim() == segment.ContentType,
                    "UPLOAD_METADATA_MISMATCH", "Uploaded size or content type does not match the registered segment.");
                verified = await _verifier.VerifyAsync(uploaded.Content, segment.ExpectedSizeBytes, segment.ChecksumSha256,
                    segment.DurationMs, cancellationToken);
            }
            catch (ProctoringException exception) when (exception.Error == ProctoringError.Conflict)
            {
                validationFailure = exception;
            }
            await using var transaction = await _repository.BeginRecordingAsync(recordingId, false, cancellationToken);
            var (recording, attempt) = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            segment = (await _repository.GetSegmentsAsync(recordingId, cancellationToken)).Single(item => item.SequenceNumber == sequenceNumber);
            if (segment.Status == ProctoringSegmentStatus.Ready)
            {
                return MapSegment(segment);
            }
            RequireUploadWindow(recording, attempt);
            if (validationFailure is not null)
            {
                segment.Status = ProctoringSegmentStatus.Failed;
                segment.FailureCode = validationFailure.Code;
            }
            else
            {
                // Promotion is under the recording lock: expiry cannot delete the final object while it is being accepted.
                // Only the backend can write verified keys; upload URLs always target the separate staging key.
                var stored = await _storage.PromoteAsync(new ProctoringStoredObject(recording.StorageBucket,
                    segment.UploadObjectKey, uploaded!.VersionId), uploaded.ETag, segment.ObjectKey, cancellationToken);
                segment.Status = ProctoringSegmentStatus.Ready;
                segment.VerifiedSizeBytes = verified!.SizeBytes;
                segment.VerifiedDurationMs = verified.DurationMs;
                segment.VerifiedAt = Now();
                segment.StorageVersionId = stored.VersionId;
                segment.FailureCode = null;
                Audit(attempt, recordingId, "VerifyProctoringSegment", new { sequenceNumber, sizeBytes = verified.SizeBytes });
            }
            segment.Revision = Guid.NewGuid();
            var segments = await _repository.GetSegmentsAsync(recordingId, cancellationToken);
            recording.Status = EffectiveStatus(recording, attempt, segments, Now());
            recording.Revision = Guid.NewGuid();
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            if (validationFailure is not null)
            {
                throw validationFailure;
            }
            return MapSegment(segment);
        });
    }

    public Task<ProctoringRecordingDto> CompleteAsync(Guid recordingId, int lastSequenceNumber, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(lastSequenceNumber >= 0 && lastSequenceNumber <= _settings.MaxSegmentsPerRecording,
                "INVALID_LAST_SEQUENCE", "lastSequenceNumber is outside the supported range.", ProctoringError.InvalidRequest);
            var initial = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            await using var transaction = await _repository.BeginRecordingAsync(recordingId, false, cancellationToken);
            var (recording, attempt) = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            if (recording.LastSequenceNumber.HasValue)
            {
                Require(recording.LastSequenceNumber == lastSequenceNumber, "RECORDING_FINALIZED", "The final segment number cannot be changed.");
                return await MapAsync(recording, attempt, 1, 20, cancellationToken);
            }
            RequireUploadWindow(recording, attempt);
            var segments = await _repository.GetSegmentsAsync(recordingId, cancellationToken);
            Require(segments.All(segment => segment.SequenceNumber <= lastSequenceNumber), "INVALID_LAST_SEQUENCE", "The final number cannot discard registered segments.");
            recording.LastSequenceNumber = lastSequenceNumber;
            recording.CompletedAt = Now();
            recording.Status = EffectiveStatus(recording, attempt, segments, Now());
            recording.Revision = Guid.NewGuid();
            Audit(attempt, recordingId, "CompleteProctoringRecording", new { lastSequenceNumber });
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return await MapAsync(recording, attempt, 1, 20, cancellationToken);
        });
    }

    public async Task UploadLocalAsync(Guid recordingId, int sequenceNumber, Stream input, CancellationToken cancellationToken)
    {
        await RunAsync(async () =>
        {
            Require(_storage.IsLocal, "LOCAL_UPLOAD_UNAVAILABLE", "Use the S3 upload URL for this server.", ProctoringError.NotFound);
            var initial = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            await using var transaction = await _repository.BeginRecordingAsync(recordingId, false, cancellationToken);
            var (recording, attempt) = await AuthorizeRecordingAsync(recordingId, true, false, cancellationToken);
            RequireUploadWindow(recording, attempt);
            var segment = (await _repository.GetSegmentsAsync(recordingId, cancellationToken)).SingleOrDefault(item => item.SequenceNumber == sequenceNumber) ?? throw Missing();
            Require(segment.Status != ProctoringSegmentStatus.Ready && Now() < segment.UploadUrlExpiresAt,
                "UPLOAD_URL_EXPIRED", "Renew the segment upload ticket before uploading.");
            await _storage.UploadLocalAsync(new ProctoringStoredObject(recording.StorageBucket, segment.UploadObjectKey),
                input, segment.ExpectedSizeBytes, segment.ChecksumSha256, cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return true;
        });
    }
}
