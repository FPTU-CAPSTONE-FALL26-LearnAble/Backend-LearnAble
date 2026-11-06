using System.Text.Json.Serialization;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class NotificationWriteRequestModel
{
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public NotificationType NotificationType { get; set; }
    public string? ActionUrl { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public NotificationAudienceRequestModel Audience { get; set; } = null!;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class NotificationAudienceRequestModel
{
    public NotificationAudienceType? Type { get; set; }
    public List<Guid>? UserIds { get; set; }
    public List<UserRole>? Roles { get; set; }
}

public sealed class NotificationQueryRequestModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public NotificationStatus? Status { get; set; }
    public bool UnreadOnly { get; set; }
    public UserRole? Role { get; set; }
}
