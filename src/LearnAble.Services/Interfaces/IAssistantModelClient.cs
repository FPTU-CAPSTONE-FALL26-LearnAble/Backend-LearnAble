using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IAssistantModelClient
{
    Task<AssistantEmbedding> EmbedAsync(string query, CancellationToken ct);
    Task<AssistantPublicTopic> ExtractPublicTopicAsync(string question, CancellationToken ct);
    Task<AssistantGeneration> GenerateAsync(AssistantModelInput input, CancellationToken ct);
}

