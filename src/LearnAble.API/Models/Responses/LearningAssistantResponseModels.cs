namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record AssistantRealtimeSessionResponseModel(Guid ConversationId, string Sdp, string Model, string Voice);

public sealed record AssistantConversationResponseModel(Guid ConversationId, Guid CourseId, Guid? MaterialId, int? SlideNumber,
    string Language, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AssistantSourceResponseModel(string Id, string Type, string Title, string Url, Guid? MaterialId,
    Guid? ChunkId, Guid? DocumentVersion, int? PageNumber, int? SlideNumber, DateTimeOffset? RetrievedAt);
public sealed record AssistantUsageResponseModel(string? Model, int InputTokens, int OutputTokens, decimal? EstimatedCostUsd);
public sealed record AssistantAnswerResponseModel(Guid MessageId, string Answer, string EvidenceStatus,
    IReadOnlyList<AssistantSourceResponseModel> Sources, bool UsedWebSearch, AssistantUsageResponseModel Usage, IReadOnlyList<string> Limitations);
public sealed record AssistantHistoryResponseModel(Guid MessageId, string Role, string Content, string Status,
    string EvidenceStatus, IReadOnlyList<AssistantSourceResponseModel> Sources, DateTimeOffset CreatedAt);

