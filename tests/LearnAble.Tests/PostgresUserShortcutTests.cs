using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Shortcuts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresUserShortcutTests
{
    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connection));
        Assert.StartsWith("learnable_exam_check_", new NpgsqlConnectionStringBuilder(connection).Database, StringComparison.Ordinal);
        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
    }

    private static async Task<AppUser> ActorAsync()
    {
        await using var database = new LearnAbleDbContext(Options());
        var actor = new AppUser
        {
            UniversityId = await database.Universities.Select(university => university.UniversityId).FirstAsync(),
            Role = UserRole.Student,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        database.Add(actor);
        await database.SaveChangesAsync();
        return actor;
    }

    private static UserShortcutService Service(LearnAbleDbContext database, AppUser actor)
    {
        var scope = new ShortcutTestScope(actor);
        return new UserShortcutService(new UserShortcutRepository(database, scope), scope, new InputActionCatalog(), TimeProvider.System);
    }

    [PostgresExamFact]
    public async Task ConcurrentCreatesCannotAssignTheSameCombinationTwice()
    {
        var actor = await ActorAsync();
        async Task<bool> CreateAsync(string actionCode)
        {
            await using var database = new LearnAbleDbContext(Options(), new ShortcutTestScope(actor));
            try
            {
                await Service(database, actor).CreateAsync(actor.UserId, new UserShortcutRequest(actionCode, "Shift+Alt+KeyN", true), default);
                return true;
            }
            catch (UserShortcutException exception) when (exception.Error == UserShortcutError.Conflict)
            {
                return false;
            }
        }

        var outcomes = await Task.WhenAll(CreateAsync("NEXT_QUESTION"), CreateAsync("PREVIOUS_QUESTION"));
        Assert.Single(outcomes, success => success);
        await using var verification = new LearnAbleDbContext(Options());
        var stored = Assert.Single(await verification.UserShortcuts.Where(shortcut => shortcut.UserId == actor.UserId).ToListAsync());
        Assert.Equal("Alt+Shift+KeyN", stored.KeyCombination);
    }

    [PostgresExamFact]
    public async Task ConcurrentUpdatesUseDatabaseRevisionToPreventLostUpdates()
    {
        var actor = await ActorAsync();
        UserShortcutDto initial;
        await using (var setup = new LearnAbleDbContext(Options(), new ShortcutTestScope(actor)))
        {
            initial = await Service(setup, actor).CreateAsync(actor.UserId, new UserShortcutRequest("NEXT_QUESTION", "Alt+KeyN", true), default);
        }
        await using var firstDatabase = new LearnAbleDbContext(Options(), new ShortcutTestScope(actor));
        await using var secondDatabase = new LearnAbleDbContext(Options(), new ShortcutTestScope(actor));
        var first = Service(firstDatabase, actor);
        var second = Service(secondDatabase, actor);
        // Both contexts retain the same original revision before either request writes.
        await first.GetMineAsync(actor.UserId, initial.ShortcutId, default);
        await second.GetMineAsync(actor.UserId, initial.ShortcutId, default);

        async Task<bool> UpdateAsync(UserShortcutService service, string key)
        {
            try
            {
                await service.UpdateAsync(actor.UserId, initial.ShortcutId, initial.Revision,
                    new UserShortcutRequest("NEXT_QUESTION", key, false), default);
                return true;
            }
            catch (UserShortcutException exception) when (exception.Error == UserShortcutError.PreconditionFailed)
            {
                return false;
            }
        }

        var outcomes = await Task.WhenAll(UpdateAsync(first, "Alt+KeyP"), UpdateAsync(second, "Alt+KeyM"));
        Assert.Single(outcomes, success => success);
        await using var verification = new LearnAbleDbContext(Options());
        var stored = await verification.UserShortcuts.SingleAsync(shortcut => shortcut.ShortcutId == initial.ShortcutId);
        Assert.NotEqual(initial.Revision, stored.Revision);
        Assert.Contains(stored.KeyCombination, new[] { "Alt+KeyP", "Alt+KeyM" });
        Assert.False(stored.IsEnabled);
    }

    [PostgresExamFact]
    public async Task DatabaseRejectsNonCanonicalKeysDuplicateActionsAndMissingOwners()
    {
        var actor = await ActorAsync();
        UserShortcut Shortcut(string action, string key, Guid owner)
        {
            return new UserShortcut
            {
                UserId = owner,
                ActionCode = action,
                KeyCombination = key,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
        }

        async Task AssertFailureAsync(UserShortcut shortcut, string sqlState)
        {
            await using var database = new LearnAbleDbContext(Options());
            database.Add(shortcut);
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
            Assert.Equal(sqlState, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
        await AssertFailureAsync(Shortcut("NEXT_QUESTION", "Shift+Alt+KeyN", actor.UserId), PostgresErrorCodes.CheckViolation);
        await AssertFailureAsync(Shortcut("NEXT_QUESTION", "Alt+KeyN", Guid.NewGuid()), PostgresErrorCodes.ForeignKeyViolation);
        await using (var setup = new LearnAbleDbContext(Options()))
        {
            setup.Add(Shortcut("NEXT_QUESTION", "Alt+KeyN", actor.UserId));
            await setup.SaveChangesAsync();
        }
        await AssertFailureAsync(Shortcut("NEXT_QUESTION", "Alt+KeyP", actor.UserId), PostgresErrorCodes.UniqueViolation);
        await AssertFailureAsync(Shortcut("PREVIOUS_QUESTION", "Alt+KeyN", actor.UserId), PostgresErrorCodes.UniqueViolation);
    }
}
