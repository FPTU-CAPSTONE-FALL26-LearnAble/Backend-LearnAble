using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class NotificationService
{
    private NotificationWriteRequest Validate(AppUser actor, NotificationWriteRequest request)
    {
        Require(!string.IsNullOrWhiteSpace(request.Title) && request.Title.Trim().Length <= 250 &&
            !string.IsNullOrWhiteSpace(request.Content) && request.Content.Length <= 20000 &&
            request.NotificationType is NotificationType.GeneralAnnouncement or NotificationType.SystemMaintenance &&
            (request.ExpiresAt is null || request.ExpiresAt > Now()), NotificationError.InvalidRequest, "INVALID_NOTIFICATION", "Invalid notification content, type or expiry.");
        Require(ValidUrl(request.ActionUrl), NotificationError.InvalidRequest, "INVALID_ACTION_URL", "actionUrl must be an internal path.");
        var audience = request.Audience;
        Require(audience is not null && Enum.IsDefined(audience.Type), NotificationError.InvalidRequest, "INVALID_AUDIENCE", "An audience is required.");
        var ids = audience!.UserIds ?? [];
        var roles = audience.Roles ?? [];
        Require(ids.Count <= 10000 && ids.All(id => id != Guid.Empty) && ids.Distinct().Count() == ids.Count &&
            roles.All(role => Enum.IsDefined(role)) && roles.Distinct().Count() == roles.Count, NotificationError.InvalidRequest, "INVALID_AUDIENCE", "Recipient IDs and roles must be valid and unique.");
        var valid = audience.Type switch
        {
            NotificationAudienceType.Users => ids.Count > 0 && roles.Count == 0,
            NotificationAudienceType.Roles => roles.Count > 0 && ids.Count == 0,
            NotificationAudienceType.University or NotificationAudienceType.System => ids.Count == 0 && roles.Count == 0,
            _ => false
        };
        Require(valid, NotificationError.InvalidRequest, "INVALID_AUDIENCE", "Supply exactly the fields required by the audience type.");
        var admin = actor.Role == LearnAble.BE.Repositories.Enums.UserRole.Admin;
        Require(admin ? audience.Type is NotificationAudienceType.Users or NotificationAudienceType.System :
            audience.Type != NotificationAudienceType.System && !roles.Contains(UserRole.Admin), NotificationError.Forbidden, "AUDIENCE_FORBIDDEN", "This audience is outside your sending scope.");
        return request with { Title = request.Title.Trim(), ExpiresAt = request.ExpiresAt?.ToUniversalTime(),
            Audience = new(audience.Type, ids.Order().ToList(), roles.Order().ToList()) };
    }

    private static bool ValidUrl(string? value)
    {
        if (value is null) return true;
        if (value.Length > 500) return false;
        var decoded = value;
        for (var index = 0; index < 3; index++) decoded = Uri.UnescapeDataString(decoded);
        return decoded.StartsWith('/') && !decoded.StartsWith("//", StringComparison.Ordinal) && !decoded.Contains('\\') &&
            !decoded.Any(char.IsControl) && Uri.TryCreate(decoded, UriKind.Relative, out _);
    }
}
