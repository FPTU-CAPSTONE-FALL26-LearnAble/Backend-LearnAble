using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IAssistantSpeechService
{
    Task<AssistantSpeechDto> GenerateAsync(Guid conversationId, Guid messageId, CancellationToken ct);
}
