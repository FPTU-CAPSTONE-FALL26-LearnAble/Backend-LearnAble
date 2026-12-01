using LearnAble.BE.Services.Exceptions;
namespace LearnAble.BE.API.Models.Common;
public static class UniversityContactETagHelper
{
    public static string Create(Guid id, Guid revision) => $"\"{id:N}-{revision:N}\"";
    public static Guid Parse(string? value, Guid id)
    {
        if (value is null)
        {
            throw new UniversityContactException(UniversityContactError.PreconditionRequired, "IF_MATCH_REQUIRED", "Supply the ETag from the contact request detail.");
        }
        var prefix = $"\"{id:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') || value.Length != prefix.Length + 33 ||
            !Guid.TryParseExact(value.AsSpan(prefix.Length, 32), "N", out var revision))
        {
            throw new UniversityContactException(UniversityContactError.PreconditionFailed, "REQUEST_CHANGED", "Invalid ETag. Reload and retry.");
        }
        return revision;
    }
}
