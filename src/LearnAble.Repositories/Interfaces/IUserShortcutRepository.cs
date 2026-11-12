using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IUserShortcutRepository
{
    Task<AppUser?> GetActorAsync(Guid userId, CancellationToken cancellationToken);
    Task<List<UserShortcut>> GetMineAsync(Guid userId, CancellationToken cancellationToken);
    Task<UserShortcut?> GetMineAsync(Guid userId, Guid shortcutId, CancellationToken cancellationToken);
    Task<bool> HasConflictAsync(Guid userId, Guid? excludedId, string actionCode, string keyCombination, CancellationToken cancellationToken);
    void AddShortcut(UserShortcut shortcut);
    void RemoveShortcut(UserShortcut shortcut);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
