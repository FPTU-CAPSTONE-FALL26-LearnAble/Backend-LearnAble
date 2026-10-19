using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class DepartmentServiceTests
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

    private static DepartmentService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<Department>(context), new GenericRepository<University>(context));

    [Fact]
    public async Task CreateAsync_Should_Add_Active_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var result = await service.CreateAsync(new CreateDepartmentRequest("ZZ", "Zoology", "desc"));

        Assert.Equal("ZZ", result.DepartmentCode);
        Assert.Equal("Zoology", result.DepartmentName);
        Assert.True(result.IsActive);
        Assert.NotNull(await context.Departments.FindAsync(result.DepartmentId));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Already_Exists()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Departments.FirstAsync();

        var request = new CreateDepartmentRequest(seeded.DepartmentCode, "Another name", null);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Treat_Code_Case_Insensitively()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Departments.FirstAsync();

        var request = new CreateDepartmentRequest(seeded.DepartmentCode.ToLowerInvariant(), "Another name", null);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_Null_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Name_And_Description()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(new CreateDepartmentRequest("ZZ", "Zoology", null));

        var updated = await service.UpdateAsync(created.DepartmentId, new UpdateDepartmentRequest("Zoology II", "new desc"));
        var reloaded = await service.GetByIdAsync(created.DepartmentId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Zoology II", reloaded.DepartmentName);
        Assert.Equal("new desc", reloaded.Description);
        Assert.Equal("ZZ", reloaded.DepartmentCode);   // code is not editable
        Assert.True(reloaded.UpdatedAt > created.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateDepartmentRequest("x", null)));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(new CreateDepartmentRequest("ZZ", "Zoology", null));

        Assert.True(await service.DeactivateAsync(created.DepartmentId));
        Assert.False((await service.GetByIdAsync(created.DepartmentId))!.IsActive);

        Assert.True(await service.ActivateAsync(created.DepartmentId));
        Assert.True((await service.GetByIdAsync(created.DepartmentId))!.IsActive);
    }

    [Fact]
    public async Task Deactivate_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.DeactivateAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAllAsync_Should_Search_And_Filter_By_IsActive()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(new CreateDepartmentRequest("ZZ", "Zoology", null));
        await service.DeactivateAsync(created.DepartmentId);

        var active = await service.GetAllAsync(new DepartmentQueryParameters { IsActive = true, PageSize = 100 });
        var inactive = await service.GetAllAsync(new DepartmentQueryParameters { IsActive = false, PageSize = 100 });
        var searched = await service.GetAllAsync(new DepartmentQueryParameters { SearchTerm = "zoolog" });

        Assert.Equal(11, active.TotalCount);                 // the 11 seeded departments
        Assert.Equal(1, inactive.TotalCount);
        Assert.Equal(created.DepartmentId, inactive.Items[0].DepartmentId);
        Assert.Equal(1, searched.TotalCount);
    }
}
