using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class MajorServiceTests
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

    private static MajorService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<Major>(context), new GenericRepository<Department>(context));

    [Fact]
    public async Task CreateAsync_Should_Add_Active_Major()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var department = await context.Departments.FirstAsync();

        var result = await service.CreateAsync(
            new CreateMajorRequest(department.DepartmentId, "ZZ_ZOO", "Zoology", "desc"));

        Assert.Equal(department.DepartmentId, result.DepartmentId);
        Assert.Equal("ZZ_ZOO", result.MajorCode);
        Assert.True(result.IsActive);
        Assert.NotNull(await context.Majors.FindAsync(result.MajorId));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Department_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateMajorRequest(Guid.NewGuid(), "ZZ_ZOO", "Zoology", null);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Already_Exists()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var department = await context.Departments.FirstAsync();
        var seeded = await context.Majors.FirstAsync();

        var request = new CreateMajorRequest(department.DepartmentId, seeded.MajorCode, "Another name", null);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Change_Code_Or_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var department = await context.Departments.FirstAsync();
        var created = await service.CreateAsync(
            new CreateMajorRequest(department.DepartmentId, "ZZ_ZOO", "Zoology", null));

        var updated = await service.UpdateAsync(created.MajorId, new UpdateMajorRequest("Zoology II", "new desc"));
        var reloaded = await service.GetByIdAsync(created.MajorId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Zoology II", reloaded.MajorName);
        Assert.Equal("ZZ_ZOO", reloaded.MajorCode);
        Assert.Equal(department.DepartmentId, reloaded.DepartmentId);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateMajorRequest("x", null)));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Majors.FirstAsync();

        Assert.True(await service.DeactivateAsync(seeded.MajorId));
        Assert.False((await service.GetByIdAsync(seeded.MajorId))!.IsActive);

        Assert.True(await service.ActivateAsync(seeded.MajorId));
        Assert.True((await service.GetByIdAsync(seeded.MajorId))!.IsActive);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var department = await context.Departments.FirstAsync();

        var result = await service.GetAllAsync(new MajorQueryParameters
        {
            DepartmentId = department.DepartmentId,
            PageSize = 100
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, m => Assert.Equal(department.DepartmentId, m.DepartmentId));
    }
}
