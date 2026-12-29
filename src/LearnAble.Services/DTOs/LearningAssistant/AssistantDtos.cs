namespace LearnAble.BE.Services.DTOs;

public sealed record StartAssistantConversationRequest(Guid CourseId, Guid? MaterialId = null, int? SlideNumber = null, string Language = "vi");
public sealed record AssistantContext(Guid? MaterialId, int? SlideNumber);
public sealed record AskAssistantRequest(string Message, string SearchMode = "auto", AssistantContext? Context = null, string? PublicSearchQuery = null)
{
    public AssistantVoiceCorrelation? VoiceCorrelation { get; init; }
}

public sealed record AssistantVoiceCorrelation(Guid SessionId, Guid TurnId);
public sealed record AssistantConversationDto(Guid ConversationId, Guid CourseId, Guid? MaterialId, int? SlideNumber, string Language, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AssistantSourceDto(string Id, string Type, string Title, string Url, Guid? MaterialId = null,
    Guid? ChunkId = null, Guid? DocumentVersion = null, int? PageNumber = null, int? SlideNumber = null, DateTimeOffset? RetrievedAt = null);
public sealed record AssistantUsageDto(string? Model, int InputTokens, int OutputTokens, decimal? EstimatedCostUsd);
public sealed record AssistantAnswerDto(Guid MessageId, string Answer, string EvidenceStatus, IReadOnlyList<AssistantSourceDto> Sources,
    bool UsedWebSearch, AssistantUsageDto Usage, IReadOnlyList<string> Limitations);
public sealed record AssistantHistoryDto(Guid MessageId, string Role, string Content, string Status, string EvidenceStatus,
    IReadOnlyList<AssistantSourceDto> Sources, DateTimeOffset CreatedAt);
public sealed record AssistantEvidence(AssistantSourceDto Source, string Text, double Score);
public sealed record AssistantEmbedding(float[] Vector, int Tokens);
public sealed record AssistantPublicTopic(string? Topic, int InputTokens, int OutputTokens);
public sealed record AssistantPassage(string Type, string Text, IReadOnlyList<string> SourceIds);
public sealed record AssistantGeneration(IReadOnlyList<AssistantPassage> Passages, bool Sufficient, int InputTokens, int OutputTokens)
{
    public string Text => string.Join("\n\n", Passages.Select(p => p.Text));
    public IReadOnlyList<string> SourceIds => Passages.SelectMany(p => p.SourceIds).Distinct(StringComparer.Ordinal).ToList();
}
public sealed record AssistantModelInput(string Question, string Language, IReadOnlyList<AssistantHistoryDto> History,
    IReadOnlyList<AssistantEvidence> Evidence, Guid? MaterialId, int? SlideNumber)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsVoiceTurn { get; init; }
}
public sealed record AssistantSearchResult(IReadOnlyList<AssistantEvidence> Evidence, int InputTokens, int OutputTokens);

