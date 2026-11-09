namespace LearnAble.BE.Services.DTOs;

/// <summary>WAV audio returned by the TTS service. CacheKey is a lowercase SHA-256 hex string.</summary>
public sealed record TtsSynthesisResult(byte[] Audio, string ContentType, string CacheKey, decimal? DurationSeconds, string? Voice, string? ModelVersion);

public sealed record TtsVoiceDto(string Id, string? Description);

public sealed record TtsVoicesDto(string? Default, IReadOnlyList<TtsVoiceDto> Voices);
