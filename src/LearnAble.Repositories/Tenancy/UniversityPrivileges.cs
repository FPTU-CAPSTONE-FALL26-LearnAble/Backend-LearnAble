using System.Security.Claims;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Tenancy;

public static class UniversityPrivileges
{
    public const string AccessVersionClaim = "access_version";
    public const string AccessVersion = "staff-admin-v1";
    public const string SystemAdministrationPolicy = "SystemAdministration";

    public static bool IsSystemAdministrator(ClaimsPrincipal principal) =>
        principal.Identity?.IsAuthenticated == true && principal.IsInRole(nameof(UserRole.Admin));
}
