namespace LearnAble.BE.Services.DTOs;

public sealed record AssistantSpeechDto(string AudioUrl, DateTimeOffset ExpiresAt);
