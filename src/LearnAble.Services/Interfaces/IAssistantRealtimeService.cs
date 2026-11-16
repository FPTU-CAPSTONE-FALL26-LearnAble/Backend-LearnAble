using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IAssistantRealtimeService
{
    Task<AssistantRealtimeSessionDto> CreateAsync(Guid conversationId, string sdp, CancellationToken ct);
}
