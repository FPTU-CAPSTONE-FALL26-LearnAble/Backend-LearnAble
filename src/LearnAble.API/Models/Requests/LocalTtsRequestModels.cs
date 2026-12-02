using System.ComponentModel.DataAnnotations;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed record TtsTextRequest([property: Required(AllowEmptyStrings = true), MaxLength(100000)] string Text);
public sealed record TtsGenerateRequest([property: MaxLength(100000)] string? Text,
    [property: Required, MaxLength(100)] string VoiceId, decimal Speed, Guid IdempotencyKey);
public sealed record TtsBatchRequest(Guid IdempotencyKey, [property: MaxLength(1000)] Guid[]? SlideIds,
    [property: Required, MaxLength(100)] string VoiceId, decimal Speed);
public sealed record TtsRegisterRequest([property: Required, MaxLength(100)] string DeviceName,
    [property: Required, MaxLength(100)] string AgentVersion, [property: Required, MaxLength(100)] string ModelVersion,
    [property: MaxLength(1000)] string Capabilities = "");
public sealed record TtsHeartbeatRequest([property: Required, MaxLength(100)] string ModelVersion,
    [property: MaxLength(1000)] string Capabilities = "");
public sealed record TtsLeaseRequest([property: Required, StringLength(64, MinimumLength = 64)] string LeaseToken);
public sealed record TtsFailRequest([property: Required, StringLength(64, MinimumLength = 64)] string LeaseToken, bool Retryable);
public sealed record TtsQuestionGenerateRequest(Guid IdempotencyKey, bool IncludeOptions = true, bool Force = false,
    [property: Required, RegularExpression("^(vi|en)$")] string Language = "vi",
    [property: MaxLength(100)] string? VoiceId = null);
