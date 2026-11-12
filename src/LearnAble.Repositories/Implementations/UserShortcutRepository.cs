using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class UserShortcutRepository : GenericRepository<UserShortcut>, IUserShortcutRepository
{
    private readonly IUniversityContext _scope;

    public UserShortcutRepository(LearnAbleDbContext context, IUniversityContext scope) : base(context)
    {
        _scope = scope;
    }

    public Task<AppUser?> GetActorAsync(Guid userId, CancellationToken cancellationToken)
    {
        // Admin's own account is hidden by the account-management filter.
        // Restrict this exception to the authenticated caller, including for Admin.
        return Context.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(user => user.UserId == userId && userId == _scope.UserId, cancellationToken);
    }

    public Task<List<UserShortcut>> GetMineAsync(Guid userId, CancellationToken cancellationToken)
    {
        return Context.UserShortcuts.AsNoTracking()
            .Where(shortcut => shortcut.UserId == userId && userId == _scope.UserId)
            .OrderBy(shortcut => shortcut.ActionCode).ThenBy(shortcut => shortcut.ShortcutId)
            .ToListAsync(cancellationToken);
    }

    public Task<UserShortcut?> GetMineAsync(Guid userId, Guid shortcutId, CancellationToken cancellationToken)
    {
        return Context.UserShortcuts.SingleOrDefaultAsync(shortcut => shortcut.ShortcutId == shortcutId &&
            shortcut.UserId == userId && userId == _scope.UserId, cancellationToken);
    }

    public Task<bool> HasConflictAsync(
        Guid userId,
        Guid? excludedId,
        string actionCode,
        string keyCombination,
        CancellationToken cancellationToken)
    {
        return Context.UserShortcuts.AnyAsync(shortcut => shortcut.UserId == userId && userId == _scope.UserId &&
            shortcut.ShortcutId != excludedId &&
            (shortcut.ActionCode == actionCode || shortcut.KeyCombination == keyCombination), cancellationToken);
    }

    public void AddShortcut(UserShortcut shortcut)
    {
        Context.UserShortcuts.Add(shortcut);
    }

    public void RemoveShortcut(UserShortcut shortcut)
    {
        Context.UserShortcuts.Remove(shortcut);
    }
}
