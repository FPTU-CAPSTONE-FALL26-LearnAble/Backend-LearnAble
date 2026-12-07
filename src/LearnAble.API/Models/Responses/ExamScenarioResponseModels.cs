namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamScenarioResponseModel(string? Content, string? Instructions, bool PreserveQuestionOrder, PlaybackResponseModel? Audio);
public sealed record ExamScenarioAudioResponseModel(string Status, string? ErrorCode, PlaybackResponseModel? Audio,
    string ProcessingMode, Guid? JobId, string? WaitingReason, DateTimeOffset? LeaseExpiresAt);
