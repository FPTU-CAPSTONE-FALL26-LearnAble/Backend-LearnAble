using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed record NotificationFilter(int Page, int PageSize, string? Search, NotificationStatus? Status);
public sealed record NotificationRecipientRow(Guid UserId, string UserCode, string Name, string Email, UserRole Role,
    DateTimeOffset? ReceivedAt, DateTimeOffset? ReadAt);
public sealed record NotificationAudienceQuery(string Type, List<Guid> UserIds, List<UserRole> Roles);
