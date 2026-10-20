using System.Security.Claims;
using LearnAble.BE.Repositories.Tenancy;

namespace LearnAble.BE.API.Tenancy;

public sealed class HttpUniversityContext(IHttpContextAccessor accessor) : IUniversityContext
{
    public Guid? UniversityId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("university_id"), out var id)
        && id != Guid.Empty ? id : null;
    public bool IsSuperAdmin => accessor.HttpContext is { } context && UniversityPrivileges.IsSystemAdministrator(context.User);
}
