using LearnAble.BE.Services.Exceptions;
namespace LearnAble.BE.API.Models.Common;
public static class StaffManagementETagHelper
{
    public static string Create(Guid id, Guid revision) => $"\"{id:N}-{revision:N}\"";
    public static Guid Parse(string? value, Guid id)
    {
        if (value is null) throw new StaffManagementException(StaffManagementError.PreconditionRequired, "IF_MATCH_REQUIRED", "Read the resource and supply its ETag in If-Match.");
        var prefix = $"\"{id:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') || value.Length != prefix.Length + 33 ||
            !Guid.TryParseExact(value.AsSpan(prefix.Length, 32), "N", out var revision))
            throw new StaffManagementException(StaffManagementError.PreconditionFailed, "RESOURCE_CHANGED", "Invalid ETag. Reload and retry.");
        return revision;
    }
}
