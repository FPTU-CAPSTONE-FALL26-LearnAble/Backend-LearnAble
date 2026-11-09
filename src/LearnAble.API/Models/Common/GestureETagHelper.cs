using System.Globalization;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Models.Common;

public static class GestureETagHelper
{
    public static string Create(Guid settingId, long version) => FormattableString.Invariant($"\"gesture-{settingId:N}-{version}\"");

    public static GestureRevisionDto Parse(string? value)
    {
        if (value is null)
            throw new GestureConfigurationException(GestureConfigurationError.PreconditionRequired, "IF_MATCH_REQUIRED", "Read current configuration and supply its ETag.");
        if (value.Length is >= 3 and <= 96 && value[0] == '"' && value[^1] == '"')
        {
            var parts = value[1..^1].Split('-');
            if (parts.Length == 3 && parts[0] == "gesture" && Guid.TryParseExact(parts[1], "N", out var id) && id != Guid.Empty &&
                long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0)
                return new(id, version);
        }
        throw new GestureConfigurationException(GestureConfigurationError.PreconditionFailed, "RESOURCE_CHANGED", "Invalid ETag. Reload and retry.");
    }
}
