using System.Security.Claims;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Tenancy;

public static class UniversityPrivileges
{
    public const string SuperAdminClaim = "is_super_admin";
    public const string SystemAdministrationPolicy = "SystemAdministration";

    public static bool IsSystemAdministrator(ClaimsPrincipal principal) =>
        principal.Identity?.IsAuthenticated == true && principal.IsInRole(nameof(UserRole.Admin)) &&
        bool.TryParse(principal.FindFirst(SuperAdminClaim)?.Value, out var enabled) && enabled;
}
