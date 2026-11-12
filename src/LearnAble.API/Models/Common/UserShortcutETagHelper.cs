using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Models.Common;

public static class UserShortcutETagHelper
{
    public static string Create(Guid shortcutId, Guid revision)
    {
        return $"\"{shortcutId:N}-{revision:N}\"";
    }

    public static Guid Parse(string? value, Guid shortcutId)
    {
        if (value is null)
        {
            throw new UserShortcutException(UserShortcutError.PreconditionRequired, "IF_MATCH_REQUIRED", "Read the shortcut and supply its ETag in If-Match.");
        }

        var prefix = $"\"{shortcutId:N}-";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith('"') ||
            value.Length != prefix.Length + 33 || !Guid.TryParseExact(value.AsSpan(prefix.Length, 32), "N", out var revision))
        {
            throw new UserShortcutException(UserShortcutError.PreconditionFailed, "SHORTCUT_CHANGED", "Invalid ETag. Reload and retry.");
        }
        return revision;
    }
}
