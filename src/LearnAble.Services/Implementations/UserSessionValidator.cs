using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class UserSessionValidator : IUserSessionValidator
{
    private readonly IAuthenticationRepository<AppUser> _users;

    public UserSessionValidator(IAuthenticationRepository<AppUser> users)
    {
        _users = users;
    }

    public async Task<bool?> ValidateAsync(Guid userId, Guid? universityId, string? role, long securityVersion, Guid? sessionId = null)
    {
        var user = await _users.GetByIdAsync(userId);
        if (user is null || user.Status != UserStatus.Active || user.UniversityId != universityId || user.Role.ToString() != role || user.SecurityVersion != securityVersion) return null;
        if (user.ActiveSessionId != sessionId) return null;
        return user.MustChangePassword;
    }

    public async Task<bool> IsCurrentAsync(Guid userId, Guid? universityId, string? role)
    {
        var user = await _users.GetByIdAsync(userId);
        return user is not null && user.Status == UserStatus.Active && user.UniversityId == universityId && user.Role.ToString() == role;
    }
}
