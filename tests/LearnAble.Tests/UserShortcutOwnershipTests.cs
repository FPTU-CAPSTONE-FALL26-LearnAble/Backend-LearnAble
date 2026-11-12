using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class UserShortcutOwnershipTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;

    public UserShortcutOwnershipTests(AudioApiFactory factory)
    {
        _factory = factory;
        using var client = factory.CreateClient();
    }

    [Theory]
    [InlineData("update")]
    [InlineData("delete")]
    [InlineData("reparent")]
    [InlineData("create")]
    public async Task ScopedPersistenceRejectsAnotherUsersShortcutEvenIfARepositoryBypassesTheReadFilter(string operation)
    {
        AppUser owner;
        AppUser attacker;
        UserShortcut shortcut;
        await using (var setup = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var university = await setup.Universities.Select(item => item.UniversityId).FirstAsync();
            owner = new AppUser { UniversityId = university, Role = UserRole.Student, Email = $"{Guid.NewGuid():N}@example.com", UserCode = Guid.NewGuid().ToString("N")[..12] };
            attacker = new AppUser { UniversityId = university, Role = UserRole.Admin, Email = $"{Guid.NewGuid():N}@example.com", UserCode = Guid.NewGuid().ToString("N")[..12] };
            shortcut = new UserShortcut { UserId = owner.UserId, ActionCode = "NEXT_QUESTION", KeyCombination = "Alt+KeyN" };
            setup.AddRange(owner, attacker, shortcut);
            await setup.SaveChangesAsync();
        }
        await using var database = new LearnAbleDbContext(_factory.DatabaseOptions, new ShortcutTestScope(attacker));
        Assert.False(await database.UserShortcuts.AnyAsync(item => item.ShortcutId == shortcut.ShortcutId));
        var loaded = await database.UserShortcuts.IgnoreQueryFilters().SingleAsync(item => item.ShortcutId == shortcut.ShortcutId);
        switch (operation)
        {
            case "update":
                loaded.IsEnabled = false;
                break;
            case "delete":
                database.Remove(loaded);
                break;
            case "reparent":
                loaded.UserId = attacker.UserId;
                break;
            case "create":
                database.Add(new UserShortcut { UserId = owner.UserId, ActionCode = "PREVIOUS_QUESTION", KeyCombination = "Alt+KeyP" });
                break;
        }
        await Assert.ThrowsAsync<UniversityAccessException>(() => database.SaveChangesAsync());
    }
}
