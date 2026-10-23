using System.Globalization;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Models.Common;

public static class ETagHelper
{
    public static string Create(Guid resourceId, uint revision)
    {
        return $"\"{resourceId:N}-{revision}\"";
    }

    public static uint ParseIfMatch(string? value, Guid resourceId)
    {
        if (value is null)
        {
            throw new ExamAuthoringException(ExamError.PreconditionRequired, "If-Match is required. Read the current resource ETag first.");
        }

        var prefix = $"\"{resourceId:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') || !uint.TryParse(value.AsSpan(prefix.Length, value.Length - prefix.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var revision))
        {
            throw new ExamAuthoringException(ExamError.PreconditionFailed, "Resource changed. Reload and retry.");
        }

        return revision;
    }
}
