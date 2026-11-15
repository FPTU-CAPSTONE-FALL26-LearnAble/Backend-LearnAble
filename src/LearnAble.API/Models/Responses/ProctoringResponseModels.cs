namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ProctoringConsentResponseModel(Guid ScheduleId, DateTimeOffset RecordingConsentAt, string PolicyVersion);
public sealed record ProctoringSegmentResponseModel(int SequenceNumber, string Status, string ContentType, long ExpectedSizeBytes,
    long? VerifiedSizeBytes, long StartedOffsetMs, long DurationMs, long? VerifiedDurationMs,
    DateTimeOffset? VerifiedAt, string? FailureCode, bool CanDeleteLocalFile);
public sealed record ProctoringRecordingResponseModel(Guid RecordingId, Guid AttemptId, string Status, Guid Revision,
    DateTimeOffset StartedAt, DateTimeOffset? CompletedAt, DateTimeOffset ExpiresAt, DateTimeOffset UploadDeadlineAt,
    int? LastSequenceNumber, int SegmentDurationSeconds, int UploadJitterMaxSeconds, long MaxSegmentSizeBytes,
    int MaxSegmentsPerRecording, string PolicyVersion, PagedResponseModel<ProctoringSegmentResponseModel> Segments,
    List<int> MissingSequenceNumbers);
public sealed record ProctoringUploadResponseModel(Guid RecordingId, int SequenceNumber, string Status, string? UploadUrl,
    string Method, Dictionary<string, string> RequiredHeaders, bool RequiresAuthentication, DateTimeOffset? ExpiresAt);
public sealed record ProctoringPlaybackResponseModel(string Url, DateTimeOffset ExpiresAt, bool RequiresAuthentication);


public sealed record ProctoringPolicyResponseModel(bool Enabled, bool RecordingRequired, string CameraUnavailablePolicy,
    string PolicyVersion, int RetentionDays, bool ConsentAccepted, int UploadGraceSeconds,
    int SegmentDurationSeconds, int UploadJitterMaxSeconds, long MaxSegmentSizeBytes);
