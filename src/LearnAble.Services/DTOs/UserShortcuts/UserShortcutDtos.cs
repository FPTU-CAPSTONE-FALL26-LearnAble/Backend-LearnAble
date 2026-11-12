namespace LearnAble.BE.Services.DTOs;

public sealed record UserShortcutRequest(string ActionCode, string KeyCombination, bool IsEnabled);

public sealed record UserShortcutDto(
    Guid ShortcutId,
    string ActionCode,
    string KeyCombination,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid Revision);

public sealed record InputActionDto(string Code, string Name, string? Description);

public sealed record UserShortcutCatalogDto(
    IReadOnlyList<InputActionDto> Actions,
    IReadOnlyList<string> KeyCodes,
    IReadOnlyList<string> ModifierOrder,
    IReadOnlyList<string> ReservedCombinations,
    bool RequiresControlAltOrMeta);
