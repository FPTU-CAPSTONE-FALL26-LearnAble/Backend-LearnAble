using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Shortcuts;

namespace LearnAble.BE.Services.Implementations;

public sealed class UserShortcutService : IUserShortcutService
{
    private readonly IUserShortcutRepository _repository;
    private readonly IUniversityAccessContext _scope;
    private readonly IInputActionCatalog _catalog;
    private readonly TimeProvider _time;

    public UserShortcutService(
        IUserShortcutRepository repository,
        IUniversityAccessContext scope,
        IInputActionCatalog catalog,
        TimeProvider time)
    {
        _repository = repository;
        _scope = scope;
        _catalog = catalog;
        _time = time;
    }

    public async Task<UserShortcutCatalogDto> GetCatalogAsync(Guid userId, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(userId, cancellationToken);
        return new UserShortcutCatalogDto(_catalog.KeyboardActions, UserShortcutRules.KeyCodes,
            UserShortcutRules.ModifierOrder, UserShortcutRules.ReservedCombinations, true);
    }

    public async Task<IReadOnlyList<UserShortcutDto>> GetMineAsync(Guid userId, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(userId, cancellationToken);
        var shortcuts = await _repository.GetMineAsync(userId, cancellationToken);
        return shortcuts.Select(MapToDto).ToList();
    }

    public async Task<UserShortcutDto> GetMineAsync(Guid userId, Guid shortcutId, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(userId, cancellationToken);
        var shortcut = Found(await _repository.GetMineAsync(userId, shortcutId, cancellationToken));
        return MapToDto(shortcut);
    }

    public async Task<UserShortcutDto> CreateAsync(Guid userId, UserShortcutRequest request, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(userId, cancellationToken);
        var normalized = UserShortcutRules.Normalize(request, _catalog);
        await EnsureAvailableAsync(userId, null, normalized, cancellationToken);
        var now = UtcNow();
        var shortcut = new UserShortcut
        {
            UserId = userId,
            ActionCode = normalized.ActionCode,
            KeyCombination = normalized.KeyCombination,
            IsEnabled = normalized.IsEnabled,
            CreatedAt = now,
            UpdatedAt = now
        };
        _repository.AddShortcut(shortcut);
        await SaveAsync(cancellationToken);
        return MapToDto(shortcut);
    }

    public async Task<UserShortcutDto> UpdateAsync(
        Guid userId,
        Guid shortcutId,
        Guid expectedRevision,
        UserShortcutRequest request,
        CancellationToken cancellationToken)
    {
        await AuthorizeAsync(userId, cancellationToken);
        var shortcut = Found(await _repository.GetMineAsync(userId, shortcutId, cancellationToken));
        EnsureRevision(shortcut, expectedRevision);
        var normalized = UserShortcutRules.Normalize(request, _catalog);
        await EnsureAvailableAsync(userId, shortcutId, normalized, cancellationToken);
        if (shortcut.ActionCode == normalized.ActionCode && shortcut.KeyCombination == normalized.KeyCombination &&
            shortcut.IsEnabled == normalized.IsEnabled)
        {
            return MapToDto(shortcut);
        }

        shortcut.ActionCode = normalized.ActionCode;
        shortcut.KeyCombination = normalized.KeyCombination;
        shortcut.IsEnabled = normalized.IsEnabled;
        shortcut.UpdatedAt = UtcNow();
        shortcut.Revision = Guid.NewGuid();
        await SaveAsync(cancellationToken);
        return MapToDto(shortcut);
    }

    public async Task DeleteAsync(Guid userId, Guid shortcutId, Guid expectedRevision, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(userId, cancellationToken);
        var shortcut = Found(await _repository.GetMineAsync(userId, shortcutId, cancellationToken));
        EnsureRevision(shortcut, expectedRevision);
        _repository.RemoveShortcut(shortcut);
        await SaveAsync(cancellationToken);
    }

    private async Task AuthorizeAsync(Guid userId, CancellationToken cancellationToken)
    {
        var actor = await _repository.GetActorAsync(userId, cancellationToken);
        if (userId != _scope.UserId || actor is null || actor.Status != UserStatus.Active || !Enum.IsDefined(actor.Role) ||
            (actor.Role == UserRole.Admin ? !_scope.IsSystemAdministrator : _scope.IsSystemAdministrator || actor.UniversityId != _scope.UniversityId))
        {
            throw new UserShortcutException(UserShortcutError.Forbidden, "FORBIDDEN", "An active authenticated owner is required.");
        }
    }

    private async Task EnsureAvailableAsync(Guid userId, Guid? excludedId, UserShortcutRequest request, CancellationToken cancellationToken)
    {
        if (await _repository.HasConflictAsync(userId, excludedId, request.ActionCode, request.KeyCombination, cancellationToken))
        {
            throw Conflict();
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        // The unique indexes and EF revision token also protect races after the friendly pre-checks.
        try
        {
            await _repository.SaveChangesAsync(cancellationToken);
        }
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw Conflict();
        }
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.Concurrency)
        {
            throw Changed();
        }
    }

    private DateTimeOffset UtcNow()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static UserShortcut Found(UserShortcut? shortcut)
    {
        return shortcut ?? throw new UserShortcutException(UserShortcutError.NotFound, "SHORTCUT_NOT_FOUND", "Shortcut not found.");
    }

    private static void EnsureRevision(UserShortcut shortcut, Guid expectedRevision)
    {
        if (shortcut.Revision != expectedRevision)
        {
            throw Changed();
        }
    }

    private static UserShortcutException Changed()
    {
        return new UserShortcutException(UserShortcutError.PreconditionFailed, "SHORTCUT_CHANGED", "Shortcut changed. Reload and retry.");
    }

    private static UserShortcutException Conflict()
    {
        return new UserShortcutException(UserShortcutError.Conflict, "SHORTCUT_CONFLICT", "The action or key combination is already assigned, including disabled shortcuts.");
    }

    private static UserShortcutDto MapToDto(UserShortcut shortcut)
    {
        return new UserShortcutDto(
            shortcut.ShortcutId,
            shortcut.ActionCode,
            shortcut.KeyCombination,
            shortcut.IsEnabled,
            shortcut.CreatedAt,
            shortcut.UpdatedAt,
            shortcut.Revision);
    }
}
