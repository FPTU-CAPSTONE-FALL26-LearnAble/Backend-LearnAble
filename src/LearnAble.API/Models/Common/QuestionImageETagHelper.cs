using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Models.Common;

public static class QuestionImageETagHelper
{
    public static string Create(Guid resourceId, Guid revision) => $"\"{resourceId:N}-{revision:N}\"";

    public static Guid Parse(string? value, Guid resourceId)
    {
        if (value is null)
        {
            throw new QuestionImageException(QuestionImageError.PreconditionRequired, "IF_MATCH_REQUIRED", "If-Match is required. Read the current resource first.");
        }
        var prefix = $"\"{resourceId:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') ||
            !Guid.TryParseExact(value.AsSpan(prefix.Length, value.Length - prefix.Length - 1), "N", out var revision))
        {
            throw new QuestionImageException(QuestionImageError.PreconditionFailed, "QUESTION_IMAGES_CHANGED", "Invalid ETag. Reload the resource and use its ETag.");
        }
        return revision;
    }
}
