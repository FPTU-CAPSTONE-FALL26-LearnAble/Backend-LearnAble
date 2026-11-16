namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record AssistantSpeechResponseModel(string AudioUrl, DateTimeOffset ExpiresAt);
