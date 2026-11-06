using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Models.Common;

public static class InvigilationETagHelper
{
    public static string Create(Guid id, Guid revision) => $"\"{id:N}-{revision:N}\"";
    public static Guid Parse(string? value, Guid id)
    {
        if (value is null) throw new InvigilationAvailabilityException(InvigilationAvailabilityError.PreconditionRequired, "IF_MATCH_REQUIRED", "Read this resource and supply its ETag.");
        var prefix = $"\"{id:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') ||
            !Guid.TryParseExact(value.AsSpan(prefix.Length, value.Length - prefix.Length - 1), "N", out var revision))
            throw new InvigilationAvailabilityException(InvigilationAvailabilityError.PreconditionFailed, "RESOURCE_CHANGED", "Invalid ETag. Reload and retry.");
        return revision;
    }
}
