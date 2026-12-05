namespace LearnAble.BE.Services.DTOs;

public sealed record ExamScenarioSnapshot(string? Content, string? Instructions, bool PreserveQuestionOrder, ExamAudio? Audio);
public sealed record ExamScenarioView(string? Content, string? Instructions, bool PreserveQuestionOrder, AttemptPlaybackDto? Audio);
public sealed record ExamScenarioAudioDto(string Status, string? ErrorCode, AttemptPlaybackDto? Audio);
