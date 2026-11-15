using System.Text.Json;
using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ActivityConsentRequestModel
{
    public bool Accepted { get; set; }
    public string PolicyVersion { get; set; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateActivitySessionRequestModel
{
    public Guid ClientSessionId { get; set; }
    public DateTimeOffset ClientStartedAt { get; set; }
    public int SchemaVersion { get; set; } = 1;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ActivityEventRequestModel
{
    public Guid ClientEventId { get; set; }
    public long SequenceNumber { get; set; }
    public string EventType { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public long ClientElapsedMs { get; set; }
    public JsonElement Metadata { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ActivityBatchRequestModel
{
    public Guid SessionId { get; set; }
    public List<ActivityEventRequestModel> Events { get; set; } = new();
}

public sealed class ActivityQueryRequestModel
{
    public string? EventType { get; set; }
    public Guid? SessionId { get; set; }
    public long? FromOffsetMs { get; set; }
    public long? ToOffsetMs { get; set; }
    public DateTimeOffset? AsOfReceivedAt { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}
