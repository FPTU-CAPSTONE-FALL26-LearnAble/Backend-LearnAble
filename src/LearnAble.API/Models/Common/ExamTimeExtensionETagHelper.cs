using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Models.Common;

public static class ExamTimeExtensionETagHelper
{
    public static string Create(Guid id, Guid revision) => $"\"{id:N}-{revision:N}\"";
    public static Guid Parse(string? value, Guid id)
    {
        if (value is null) throw new ExamTimeExtensionException(ExamTimeExtensionError.PreconditionRequired, "IF_MATCH_REQUIRED", "Read the attempt's time-extension state and supply its ETag.");
        var prefix = $"\"{id:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') ||
            !Guid.TryParseExact(value.AsSpan(prefix.Length, value.Length - prefix.Length - 1), "N", out var revision))
            throw new ExamTimeExtensionException(ExamTimeExtensionError.PreconditionFailed, "ATTEMPT_CHANGED", "Invalid ETag. Reload and retry.");
        return revision;
    }
}
