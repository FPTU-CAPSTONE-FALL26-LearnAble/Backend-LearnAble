using System.Text.Json;

namespace LearnAble.BE.Services.DTOs;

public sealed record ActivityPolicyDto(bool Enabled, string PolicyVersion, int RetentionDays, bool ConsentAccepted,
    int UploadGraceSeconds, int MaxBatchSize, int MaxMetadataBytes, int FlushIntervalSeconds, int FlushJitterSeconds,
    IReadOnlyList<string> EventTypes);
public sealed record ActivityConsentDto(Guid ScheduleId, DateTimeOffset ConsentAt, string PolicyVersion);
public sealed record CreateActivitySessionRequest(Guid ClientSessionId, DateTimeOffset ClientStartedAt, int SchemaVersion);
public sealed record ActivitySessionDto(Guid SessionId, Guid AttemptId, Guid ClientSessionId, int SchemaVersion,
    DateTimeOffset ServerTime, DateTimeOffset ClientStartedAt, DateTimeOffset? TimelineAnchorAt, string TimeBasis,
    DateTimeOffset ExpiresAt, DateTimeOffset UploadDeadlineAt);
public sealed record ActivityEventRequest(Guid ClientEventId, long SequenceNumber, string EventType,
    DateTimeOffset OccurredAt, long ClientElapsedMs, JsonElement Metadata);
public sealed record ActivityBatchRequest(Guid SessionId, List<ActivityEventRequest>? Events);
public sealed record ActivityBatchDto(List<Guid> AcceptedEventIds, List<Guid> DuplicateEventIds, DateTimeOffset ServerTime);
public sealed record ActivityQuery(string? EventType = null, Guid? SessionId = null, long? FromOffsetMs = null,
    long? ToOffsetMs = null, DateTimeOffset? AsOfReceivedAt = null, int Page = 1, int PageSize = 50);
public sealed record ActivityVideoDto(string Status, Guid? RecordingId, int? SequenceNumber, long? SeekOffsetMs, string SyncQuality);
public sealed record ActivityEventDto(Guid ActivityId, Guid SessionId, Guid ClientEventId, long SequenceNumber,
    string EventType, DateTimeOffset OccurredAt, DateTimeOffset ReceivedAt, long ClientElapsedMs, long? AttemptOffsetMs,
    string TimeBasis, JsonElement Metadata, ActivityVideoDto Video);
public sealed record ActivityPageDto(PagedResult<ActivityEventDto> Events, DateTimeOffset AsOfReceivedAt);
public sealed record ActivitySequenceRangeDto(long From, long To);
public sealed record ActivitySessionSummaryDto(Guid SessionId, Guid ClientSessionId, string TimeBasis, int EventCount,
    long HighestSequenceNumber, List<ActivitySequenceRangeDto> MissingRanges);
public sealed record ActivitySummaryDto(Guid AttemptId, bool Enabled, int TotalCount, DateTimeOffset AsOfReceivedAt,
    Dictionary<string, int> CountsByEventType, List<ActivitySessionSummaryDto> Sessions, bool MissingTailDetectable);
