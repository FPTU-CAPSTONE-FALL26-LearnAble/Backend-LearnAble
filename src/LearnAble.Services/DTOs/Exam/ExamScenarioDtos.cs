namespace LearnAble.BE.Services.DTOs;

public sealed record ExamScenarioSnapshot(string? Content, string? Instructions, bool PreserveQuestionOrder, ExamAudio? Audio);
public sealed record ExamScenarioView(string? Content, string? Instructions, bool PreserveQuestionOrder, AttemptPlaybackDto? Audio);
public sealed record ExamScenarioAudioDto(string Status, string? ErrorCode, AttemptPlaybackDto? Audio,
    string ProcessingMode = "LocalAgent", Guid? JobId = null, string? WaitingReason = null, DateTimeOffset? LeaseExpiresAt = null);
public sealed record ScenarioAudioRetryDto(string Language = "vi", string? VoiceId = null);
