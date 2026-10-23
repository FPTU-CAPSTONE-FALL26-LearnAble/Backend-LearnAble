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

    public async Task<bool> IsCurrentAsync(Guid userId, Guid universityId, string? role, bool isSuperAdmin)
    {
        var user = await _users.GetByIdAsync(userId);
        return user is not null && user.Status == UserStatus.Active && user.UniversityId == universityId && user.Role.ToString() == role && user.IsSuperAdmin == isSuperAdmin && (!isSuperAdmin || user.Role == UserRole.Admin);
    }
}
