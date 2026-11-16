namespace LearnAble.BE.Services.DTOs;

public sealed record AssistantRealtimeSessionDto(Guid ConversationId, string Sdp, string Model, string Voice);
