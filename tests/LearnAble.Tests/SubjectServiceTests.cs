using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class SubjectServiceTests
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

    private static SubjectService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<Subject>(context), new GenericRepository<Department>(context), new GenericRepository<University>(context));

    [Fact]
    public async Task CreateAsync_Should_Add_Subject_With_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var department = await context.Departments.FirstAsync();

        var result = await service.CreateAsync(
            new CreateSubjectRequest(department.DepartmentId, "ZZZ999", "Zoology Basics", "Sinh vat hoc", "desc"));

        Assert.Equal(department.DepartmentId, result.DepartmentId);
        Assert.Equal("ZZZ999", result.SubjectCode);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_Null_Department()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        // department_id is nullable - general-education subjects have no owning department.
        var result = await service.CreateAsync(
            new CreateSubjectRequest(null, "ZZZ998", "Standalone Subject", null, null));

        Assert.Null(result.DepartmentId);
        Assert.Equal("ZZZ998", result.SubjectCode);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Department_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateSubjectRequest(Guid.NewGuid(), "ZZZ997", "Orphan", null, null);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Already_Exists()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Subjects.FirstAsync();

        var request = new CreateSubjectRequest(null, seeded.SubjectCode, "Duplicate", null, null);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Change_Code()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(new CreateSubjectRequest(null, "ZZZ996", "Before", null, null));

        var updated = await service.UpdateAsync(created.SubjectId,
            new UpdateSubjectRequest("After", "Sau", "new desc"));
        var reloaded = await service.GetByIdAsync(created.SubjectId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("After", reloaded.SubjectNameEn);
        Assert.Equal("Sau", reloaded.SubjectNameVi);
        Assert.Equal("ZZZ996", reloaded.SubjectCode);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateSubjectRequest("x", null, null)));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Subjects.FirstAsync();

        Assert.True(await service.DeactivateAsync(seeded.SubjectId));
        Assert.False((await service.GetByIdAsync(seeded.SubjectId))!.IsActive);

        Assert.True(await service.ActivateAsync(seeded.SubjectId));
        Assert.True((await service.GetByIdAsync(seeded.SubjectId))!.IsActive);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Department_And_Page()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var department = await context.Departments.FirstAsync();

        var result = await service.GetAllAsync(new SubjectQueryParameters
        {
            DepartmentId = department.DepartmentId,
            PageSize = 100
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, s => Assert.Equal(department.DepartmentId, s.DepartmentId));
    }
}
