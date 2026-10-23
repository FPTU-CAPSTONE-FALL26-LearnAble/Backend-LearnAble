using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Materials;

namespace LearnAble.BE.API.Tenancy;

public sealed class HttpMaterialAccessContext(IHttpContextAccessor accessor) : IMaterialAccessContext
{
    public bool CanManage => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user && (user.IsInRole("Lecturer") || user.IsInRole("Admin"));
}
