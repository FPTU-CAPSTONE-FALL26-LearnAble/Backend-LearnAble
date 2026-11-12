namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record UserShortcutResponseModel(
    Guid ShortcutId,
    string ActionCode,
    string KeyCombination,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string ETag);

public sealed record ShortcutActionResponseModel(string Code, string Name, string? Description);

public sealed record UserShortcutCatalogResponseModel(
    IReadOnlyList<ShortcutActionResponseModel> Actions,
    IReadOnlyList<string> KeyCodes,
    IReadOnlyList<string> ModifierOrder,
    IReadOnlyList<string> ReservedCombinations,
    bool RequiresControlAltOrMeta);
