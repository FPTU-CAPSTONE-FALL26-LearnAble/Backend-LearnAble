using System.Text.Json;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ActivityPolicyResponseModel(bool Enabled, string PolicyVersion, int RetentionDays, bool ConsentAccepted,
    int UploadGraceSeconds, int MaxBatchSize, int MaxMetadataBytes, int FlushIntervalSeconds, int FlushJitterSeconds,
    IReadOnlyList<string> EventTypes);
public sealed record ActivityConsentResponseModel(Guid ScheduleId, DateTimeOffset ConsentAt, string PolicyVersion);
public sealed record ActivitySessionResponseModel(Guid SessionId, Guid AttemptId, Guid ClientSessionId, int SchemaVersion,
    DateTimeOffset ServerTime, DateTimeOffset ClientStartedAt, DateTimeOffset? TimelineAnchorAt, string TimeBasis,
    DateTimeOffset ExpiresAt, DateTimeOffset UploadDeadlineAt);
public sealed record ActivityBatchResponseModel(List<Guid> AcceptedEventIds, List<Guid> DuplicateEventIds, DateTimeOffset ServerTime);
public sealed record ActivityVideoResponseModel(string Status, Guid? RecordingId, int? SequenceNumber, long? SeekOffsetMs, string SyncQuality);
public sealed record ActivityEventResponseModel(Guid ActivityId, Guid SessionId, Guid ClientEventId, long SequenceNumber,
    string EventType, DateTimeOffset OccurredAt, DateTimeOffset ReceivedAt, long ClientElapsedMs, long? AttemptOffsetMs,
    string TimeBasis, JsonElement Metadata, ActivityVideoResponseModel Video);
public sealed record ActivityPageResponseModel(PagedResponseModel<ActivityEventResponseModel> Events, DateTimeOffset AsOfReceivedAt);
public sealed record ActivitySequenceRangeResponseModel(long From, long To);
public sealed record ActivitySessionSummaryResponseModel(Guid SessionId, Guid ClientSessionId, string TimeBasis, int EventCount,
    long HighestSequenceNumber, List<ActivitySequenceRangeResponseModel> MissingRanges);
public sealed record ActivitySummaryResponseModel(Guid AttemptId, bool Enabled, int TotalCount, DateTimeOffset AsOfReceivedAt,
    Dictionary<string, int> CountsByEventType, List<ActivitySessionSummaryResponseModel> Sessions, bool MissingTailDetectable);
