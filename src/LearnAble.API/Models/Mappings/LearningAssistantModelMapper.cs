using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class LearningAssistantModelMapper
{
    public static StartAssistantConversationRequest ToServiceDto(this StartAssistantConversationRequestModel m) =>
        new(m.CourseId, m.MaterialId, m.SlideNumber, m.Language);
    public static AskAssistantRequest ToServiceDto(this AskAssistantRequestModel m) =>
        new(m.Message, m.SearchMode, m.Context is null ? null : new AssistantContext(m.Context.MaterialId, m.Context.SlideNumber), m.PublicSearchQuery);
    public static AssistantConversationResponseModel ToResponseModel(this AssistantConversationDto d) =>
        new(d.ConversationId, d.CourseId, d.MaterialId, d.SlideNumber, d.Language, d.CreatedAt, d.UpdatedAt);
    public static AssistantSourceResponseModel ToResponseModel(this AssistantSourceDto d) =>
        new(d.Id, d.Type, d.Title, d.Url, d.MaterialId, d.ChunkId, d.DocumentVersion, d.PageNumber, d.SlideNumber, d.RetrievedAt);
    public static AssistantAnswerResponseModel ToResponseModel(this AssistantAnswerDto d) =>
        new(d.MessageId, d.Answer, d.EvidenceStatus, d.Sources.Select(ToResponseModel).ToList(), d.UsedWebSearch,
            new AssistantUsageResponseModel(d.Usage.Model, d.Usage.InputTokens, d.Usage.OutputTokens, d.Usage.EstimatedCostUsd), d.Limitations);
    public static AssistantHistoryResponseModel ToResponseModel(this AssistantHistoryDto d) =>
        new(d.MessageId, d.Role, d.Content, d.Status, d.EvidenceStatus, d.Sources.Select(ToResponseModel).ToList(), d.CreatedAt);
}

