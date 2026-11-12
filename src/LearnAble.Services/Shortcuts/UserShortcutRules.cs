using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Shortcuts;

public static class UserShortcutRules
{
    public static IReadOnlyList<string> ModifierOrder { get; } = Array.AsReadOnly(new[] { "Ctrl", "Alt", "Shift", "Meta" });

    public static IReadOnlyList<string> KeyCodes { get; } = Array.AsReadOnly(
        Enumerable.Range('A', 26).Select(value => "Key" + (char)value)
            .Concat(Enumerable.Range(0, 10).Select(value => "Digit" + (char)('0' + value)))
            .Concat(new[] { "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End", "PageUp", "PageDown", "Space", "Enter", "Escape" })
            .ToArray());

    // These are common browser/OS commands. The client must also handle platform-specific restrictions.
    public static IReadOnlyList<string> ReservedCombinations { get; } = Array.AsReadOnly(new[]
    {
        "Ctrl+KeyW", "Ctrl+Shift+KeyW", "Ctrl+KeyT", "Ctrl+Shift+KeyT", "Ctrl+KeyN", "Ctrl+Shift+KeyN",
        "Ctrl+KeyL", "Ctrl+KeyR", "Ctrl+Shift+KeyR", "Ctrl+KeyP", "Ctrl+KeyS", "Ctrl+KeyF",
        "Meta+KeyW", "Shift+Meta+KeyW", "Meta+KeyT", "Shift+Meta+KeyT", "Meta+KeyN", "Shift+Meta+KeyN",
        "Meta+KeyL", "Meta+KeyR", "Shift+Meta+KeyR", "Meta+KeyP", "Meta+KeyS", "Meta+KeyF", "Meta+KeyQ",
        "Alt+Space"
    });

    public static UserShortcutRequest Normalize(UserShortcutRequest request, IInputActionCatalog catalog)
    {
        var actionCode = request.ActionCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!catalog.KeyboardActions.Any(action => action.Code == actionCode))
        {
            throw Invalid("UNSUPPORTED_ACTION", "Choose an action from the shortcut catalog.");
        }

        var combination = NormalizeCombination(request.KeyCombination);
        return new UserShortcutRequest(actionCode, combination, request.IsEnabled);
    }

    public static string NormalizeCombination(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            throw Invalid("INVALID_KEY_COMBINATION", "Supply a key combination of at most 64 characters.");
        }

        var parts = value.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = new HashSet<string>(StringComparer.Ordinal);
        string? keyCode = null;
        foreach (var part in parts)
        {
            var modifier = ModifierOrder.FirstOrDefault(candidate => candidate.Equals(part, StringComparison.OrdinalIgnoreCase));
            if (modifier is not null)
            {
                if (!modifiers.Add(modifier))
                {
                    throw Invalid("DUPLICATE_MODIFIER", "A modifier can appear only once.");
                }
                continue;
            }

            var key = KeyCodes.FirstOrDefault(candidate => candidate.Equals(part, StringComparison.OrdinalIgnoreCase));
            if (key is null || keyCode is not null)
            {
                throw Invalid("UNSUPPORTED_KEY", "Supply exactly one supported KeyboardEvent.code.");
            }
            keyCode = key;
        }

        if (keyCode is null || !modifiers.Any(modifier => modifier is "Ctrl" or "Alt" or "Meta"))
        {
            throw Invalid("MODIFIER_REQUIRED", "Use Ctrl, Alt or Meta with one supported key.");
        }

        var normalized = string.Join("+", ModifierOrder.Where(modifiers.Contains).Append(keyCode));
        if (ReservedCombinations.Contains(normalized, StringComparer.Ordinal))
        {
            throw Invalid("RESERVED_KEY_COMBINATION", "This key combination is reserved for the browser or operating system.");
        }
        return normalized;
    }

    private static UserShortcutException Invalid(string code, string message)
    {
        return new UserShortcutException(UserShortcutError.InvalidRequest, code, message);
    }
}
