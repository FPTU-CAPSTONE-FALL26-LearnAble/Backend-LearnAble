using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ILearningAssistantService
{
    Task<AssistantConversationDto> GetRealtimeContextAsync(Guid conversationId, CancellationToken ct);
    Task<string> GetSpeechTextAsync(Guid conversationId, Guid messageId, CancellationToken ct);
    Task<AssistantConversationDto> CreateAsync(StartAssistantConversationRequest request, CancellationToken ct);
    Task<IReadOnlyList<AssistantConversationDto>> ListAsync(Guid courseId, int page, int size, CancellationToken ct);
    Task<IReadOnlyList<AssistantHistoryDto>> HistoryAsync(Guid conversationId, int page, int size, CancellationToken ct);
    Task DeleteAsync(Guid conversationId, CancellationToken ct);
    Task DeleteAllAsync(CancellationToken ct);
    Task<AssistantAnswerDto> AskAsync(Guid conversationId, AskAssistantRequest request, CancellationToken ct);
}

