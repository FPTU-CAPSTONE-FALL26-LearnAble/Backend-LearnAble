using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class LecturerProfileServiceTests
{
    // EnsureCreated is what makes the InMemory provider apply HasData seed rows.
    private static async Task<LearnAbleDbContext> CreateInMemoryContextAsync()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new LearnAbleDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }

    private static LecturerProfileService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<LecturerProfile>(context),
            new GenericRepository<AppUser>(context),
            new GenericRepository<Department>(context));

    /// <summary>
    /// Every seeded lecturer already owns a profile and user_id is UNIQUE,
    /// so a happy-path create needs a brand new user.
    /// </summary>
    private static async Task<AppUser> AddFreeUserAsync(LearnAbleDbContext context, UserRole role)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var user = new AppUser
        {
            UserCode = $"TMP{suffix}",
            Email = $"{suffix}@learnable.edu.vn",
            PasswordHash = "hash",
            FullName = "Temp User",
            Role = role
        };
        context.AppUsers.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task CreateAsync_Should_Attach_Profile_To_A_Lecturer()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var lecturer = await AddFreeUserAsync(context, UserRole.Lecturer);
        var department = await context.Departments.FirstAsync();

        var result = await service.CreateAsync(new CreateLecturerProfileRequest(
            lecturer.UserId, department.DepartmentId, "Senior Lecturer", "Z-101",
            new DateOnly(2020, 8, 1), "bio"));

        Assert.Equal(lecturer.UserId, result.UserId);
        Assert.Equal(UserRole.Lecturer, result.UserRole);
        Assert.Equal(department.DepartmentId, result.DepartmentId);
        Assert.Equal("Senior Lecturer", result.AcademicRank);
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_A_Profile_Without_A_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var lecturer = await AddFreeUserAsync(context, UserRole.Lecturer);

        var result = await service.CreateAsync(
            new CreateLecturerProfileRequest(lecturer.UserId, null, null, null, null, null));

        Assert.Null(result.DepartmentId);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_User_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateLecturerProfileRequest(Guid.NewGuid(), null, null, null, null, null);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_User_Is_Not_A_Lecturer()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        // The admin is the one seeded user with no profile - and the wrong role.
        var admin = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Admin);

        var request = new CreateLecturerProfileRequest(admin.UserId, null, null, null, null, null);

        await Assert.ThrowsAsync<InvalidRequestException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_The_Lecturer_Already_Has_A_Profile()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.LecturerProfiles.FirstAsync();

        var request = new CreateLecturerProfileRequest(seeded.UserId, null, null, null, null, null);

        await Assert.ThrowsAsync<DuplicateProfileException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Department_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var lecturer = await AddFreeUserAsync(context, UserRole.Lecturer);

        var request = new CreateLecturerProfileRequest(lecturer.UserId, Guid.NewGuid(), null, null, null, null);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Reassign_The_User()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.LecturerProfiles.FirstAsync();

        var updated = await service.UpdateAsync(seeded.LecturerProfileId,
            new UpdateLecturerProfileRequest(null, "Professor", "Z-999", new DateOnly(2010, 1, 1), "new bio"));
        var reloaded = await service.GetByIdAsync(seeded.LecturerProfileId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Professor", reloaded.AcademicRank);
        Assert.Equal(seeded.UserId, reloaded.UserId);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new UpdateLecturerProfileRequest(null, null, null, null, null);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task DeleteAsync_Should_Remove_The_Profile_But_Free_The_User()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.LecturerProfiles.FirstAsync();
        var userId = seeded.UserId;

        Assert.True(await service.DeleteAsync(seeded.LecturerProfileId));
        Assert.Null(await service.GetByIdAsync(seeded.LecturerProfileId));
        Assert.NotNull(await context.AppUsers.FindAsync(userId));

        // The user is now free, so a fresh profile can be attached again.
        var recreated = await service.CreateAsync(
            new CreateLecturerProfileRequest(userId, null, null, null, null, null));
        Assert.Equal(userId, recreated.UserId);
    }

    [Fact]
    public async Task DeleteAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.LecturerProfiles.FirstAsync();

        var result = await service.GetAllAsync(new LecturerProfileQueryParameters
        {
            DepartmentId = seeded.DepartmentId,
            PageSize = 100
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, lp => Assert.Equal(seeded.DepartmentId, lp.DepartmentId));
    }
}
