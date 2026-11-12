using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IUserShortcutService
{
    Task<UserShortcutCatalogDto> GetCatalogAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<UserShortcutDto>> GetMineAsync(Guid userId, CancellationToken cancellationToken);
    Task<UserShortcutDto> GetMineAsync(Guid userId, Guid shortcutId, CancellationToken cancellationToken);
    Task<UserShortcutDto> CreateAsync(Guid userId, UserShortcutRequest request, CancellationToken cancellationToken);
    Task<UserShortcutDto> UpdateAsync(Guid userId, Guid shortcutId, Guid expectedRevision, UserShortcutRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid userId, Guid shortcutId, Guid expectedRevision, CancellationToken cancellationToken);
}
