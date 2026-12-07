namespace LearnAble.BE.Services.DTOs;

public sealed record TtsGenerateDto(string? Text, string VoiceId, decimal Speed, Guid IdempotencyKey);
public sealed record TtsAudioDto(Guid AudioId, int Version, string TextSnapshot, string VoiceId, decimal Speed,
    string ModelId, string ModelVersion, string Status, double? DurationSeconds, DateTimeOffset CreatedAt, DateTimeOffset? ApprovedAt);
public sealed record TtsPageDto(Guid SlideId, int SlideNumber, string UnitKind, string OriginalText, string TtsText,
    string ExtractionStatus, Guid? PublishedAudioId, IReadOnlyList<TtsAudioDto> AudioVersions);
public sealed record TtsJobDto(Guid JobId, Guid SlideId, Guid AudioId, int AudioVersion, string Status,
    int AttemptCount, string? ErrorCode, DateTimeOffset? LeaseExpiresAt, Guid? BatchId);
public sealed record TtsBatchDto(Guid BatchId, IReadOnlyList<TtsJobDto> Jobs);
public sealed record TtsClaimDto(Guid JobId, Guid? SlideId, string LeaseToken, DateTimeOffset LeaseExpiresAt,
    string TextSnapshot, string VoiceId, decimal Speed, string ModelId, string ModelVersion,
    string JobType = "MaterialSlide", Guid? QuestionId = null, Guid? OptionId = null, string? Language = null,
    Guid? PaperId = null, string? SourceHash = null, Guid? SourceRevision = null);
public sealed record TtsQuestionGenerateDto(Guid IdempotencyKey, bool IncludeOptions = true, bool Force = false,
    string Language = "vi", string? VoiceId = null);
public sealed record TtsQuestionJobDto(Guid JobId, Guid QuestionId, Guid? OptionId, string Status, string Segment = "Question");
public sealed record TtsDeviceDto(Guid AgentId, string DeviceName, string AgentVersion, string ModelVersion,
    string Capabilities, DateTimeOffset LastSeenAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);
public sealed record TtsPairDto(Guid AgentId, string Token, DateTimeOffset ExpiresAt);
public sealed record TtsIdentityDto(Guid AgentId, Guid LecturerId, Guid UniversityId, long SecurityVersion);
public sealed record TtsLinkDto(string Url, DateTimeOffset ExpiresAt);
public sealed record TtsLeaseDto(DateTimeOffset LeaseExpiresAt);
public sealed record TtsPlaybackDto(string Availability, TtsLinkDto? Playback);
public sealed record TtsStudentPageDto(Guid SlideId, int SlideNumber, bool HasPublishedAudio);
public sealed record TtsQuestionVoiceDto(string Language, string VoiceId, string ModelId, string ModelVersion);
public sealed record TtsOptionsDto(string ModelId, string ModelVersion, string VoiceId, decimal SynthesisSpeed,
    IReadOnlyList<TtsQuestionVoiceDto>? QuestionVoices = null);
