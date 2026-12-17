namespace LearnAble.BE.API.Models.RequestModel;

public sealed class StartAssistantRealtimeRequestModel
{
    public string Sdp { get; set; } = string.Empty;
    public bool ClientManagedTurns { get; set; }
}

public sealed class StartAssistantConversationRequestModel
{
    public Guid CourseId { get; set; }
    public Guid? MaterialId { get; set; }
    public int? SlideNumber { get; set; }
    public string Language { get; set; } = "vi";
}
public sealed class AssistantContextRequestModel
{
    public Guid? MaterialId { get; set; }
    public int? SlideNumber { get; set; }
}
public sealed class AskAssistantRequestModel
{
    public string Message { get; set; } = string.Empty;
    public string SearchMode { get; set; } = "auto";
    public AssistantContextRequestModel? Context { get; set; }
    /// <summary>Explicit public topic only. Never copy private course text, personal details or identifiers here.</summary>
    public string? PublicSearchQuery { get; set; }
    public bool Stream { get; set; }
}
public sealed class AssistantPageRequestModel
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

