using LearnAble.BE.Services.Interfaces;
using System.Security.Claims;
using LearnAble.BE.Services.Security;

namespace LearnAble.BE.API.Tenancy;
public sealed class HttpUniversityContext(IHttpContextAccessor accessor) : IUniversityAccessContext
{
    public string? Role => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.Role);
    public long? SecurityVersion => accessor.HttpContext?.User.Identity?.IsAuthenticated == true ? long.TryParse(accessor.HttpContext.User.FindFirstValue("security_version"), out var value) ? value : 0 : null;
    public Guid? UserId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
    public Guid? UniversityId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("university_id"), out var id) && id != Guid.Empty ? id : null;
    public bool IsSystemAdministrator => accessor.HttpContext is { } context && UniversityPrivileges.IsSystemAdministrator(context.User);
}
