namespace LearnAble.BE.Services.DTOs;

public sealed record ProctoringConsentDto(Guid ScheduleId, DateTimeOffset RecordingConsentAt, string PolicyVersion);
public sealed record RegisterProctoringSegmentRequest(int SequenceNumber, string ContentType, long SizeBytes,
    string Sha256, long StartedOffsetMs, long DurationMs);
public sealed record ProctoringSegmentDto(int SequenceNumber, string Status, string ContentType, long ExpectedSizeBytes,
    long? VerifiedSizeBytes, long StartedOffsetMs, long DurationMs, long? VerifiedDurationMs,
    DateTimeOffset? VerifiedAt, string? FailureCode, bool CanDeleteLocalFile);
public sealed record ProctoringRecordingDto(Guid RecordingId, Guid AttemptId, string Status, Guid Revision,
    DateTimeOffset StartedAt, DateTimeOffset? CompletedAt, DateTimeOffset ExpiresAt, DateTimeOffset UploadDeadlineAt,
    int? LastSequenceNumber, int SegmentDurationSeconds, int UploadJitterMaxSeconds, long MaxSegmentSizeBytes,
    int MaxSegmentsPerRecording, string PolicyVersion, PagedResult<ProctoringSegmentDto> Segments,
    List<int> MissingSequenceNumbers);
public sealed record ProctoringRecordingCreatedDto(ProctoringRecordingDto Recording, bool Created);
public sealed record ProctoringUploadDto(Guid RecordingId, int SequenceNumber, string Status, string? UploadUrl,
    string Method, Dictionary<string, string> RequiredHeaders, bool RequiresAuthentication, DateTimeOffset? ExpiresAt);
public sealed record ProctoringPlaybackDto(string Url, DateTimeOffset ExpiresAt, bool RequiresAuthentication);
public sealed record VerifiedProctoringMedia(long SizeBytes, long DurationMs, string Sha256);

public sealed record ProctoringLocalContentDto(Stream Content, long SizeBytes, string ContentType);

public sealed record ProctoringPolicyDto(bool Enabled, bool RecordingRequired, string CameraUnavailablePolicy,
    string PolicyVersion, int RetentionDays, bool ConsentAccepted, int UploadGraceSeconds,
    int SegmentDurationSeconds, int UploadJitterMaxSeconds, long MaxSegmentSizeBytes);
