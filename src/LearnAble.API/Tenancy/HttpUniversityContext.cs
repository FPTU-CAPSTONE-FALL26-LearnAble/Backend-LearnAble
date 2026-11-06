using LearnAble.BE.Services.Interfaces;
using System.Security.Claims;
using LearnAble.BE.Services.Security;

namespace LearnAble.BE.API.Tenancy;
public sealed class HttpUniversityContext(IHttpContextAccessor accessor) : IUniversityAccessContext
{
    public Guid? UserId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
    public Guid? UniversityId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("university_id"), out var id) && id != Guid.Empty ? id : null;
    public bool IsSystemAdministrator => accessor.HttpContext is { } context && UniversityPrivileges.IsSystemAdministrator(context.User);
}
