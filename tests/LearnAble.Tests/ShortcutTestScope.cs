using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Tests;

internal sealed class ShortcutTestScope : IUniversityContext, IUniversityAccessContext
{
    public Guid? UserId { get; }
    public Guid? UniversityId { get; }
    public string? Role { get; }
    public bool IsSystemAdministrator { get; }

    public ShortcutTestScope(AppUser user)
    {
        UserId = user.UserId;
        UniversityId = user.UniversityId;
        Role = user.Role.ToString();
        IsSystemAdministrator = user.Role == UserRole.Admin;
    }
}
