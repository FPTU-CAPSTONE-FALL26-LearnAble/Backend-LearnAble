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

public class SyllabusServiceTests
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

    private static SyllabusService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<Syllabus>(context), new GenericRepository<Subject>(context));

    [Fact]
    public async Task CreateAsync_Should_Record_The_Author()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);

        var result = await service.CreateAsync(new CreateSyllabusRequest(
            subject.SubjectId, "ZZZ-SYL-V1", "Probe Syllabus", "1.0", lecturer.UserId, UserRole.Lecturer));

        Assert.Equal(subject.SubjectId, result.SubjectId);
        Assert.Equal(lecturer.UserId, result.CreatedBy);
        Assert.Equal(UserRole.Lecturer, result.AuthorRole);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Subject_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);

        var request = new CreateSyllabusRequest(
            Guid.NewGuid(), "ZZZ-SYL-V1", "Orphan", "1.0", lecturer.UserId, UserRole.Lecturer);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Already_Exists()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var seeded = await context.Syllabi.FirstAsync();

        var request = new CreateSyllabusRequest(
            subject.SubjectId, seeded.SyllabusCode, "Duplicate", "1.0", lecturer.UserId, UserRole.Lecturer);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Name_And_Version_Only()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var created = await service.CreateAsync(new CreateSyllabusRequest(
            subject.SubjectId, "ZZZ-SYL-V1", "Before", "1.0", lecturer.UserId, UserRole.Lecturer));

        var updated = await service.UpdateAsync(created.SyllabusId, new UpdateSyllabusRequest("After", "2.0"));
        var reloaded = await service.GetByIdAsync(created.SyllabusId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("After", reloaded.SyllabusName);
        Assert.Equal("2.0", reloaded.Version);
        Assert.Equal("ZZZ-SYL-V1", reloaded.SyllabusCode);
        Assert.Equal(lecturer.UserId, reloaded.CreatedBy);   // author is not reassigned
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateSyllabusRequest("x", "1.0")));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Syllabi.FirstAsync();

        Assert.True(await service.DeactivateAsync(seeded.SyllabusId));
        Assert.False((await service.GetByIdAsync(seeded.SyllabusId))!.IsActive);

        Assert.True(await service.ActivateAsync(seeded.SyllabusId));
        Assert.True((await service.GetByIdAsync(seeded.SyllabusId))!.IsActive);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Subject_And_Author()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Syllabi.FirstAsync();

        var bySubject = await service.GetAllAsync(new SyllabusQueryParameters
        {
            SubjectId = seeded.SubjectId,
            PageSize = 100
        });
        var byAuthor = await service.GetAllAsync(new SyllabusQueryParameters
        {
            CreatedBy = seeded.CreatedBy,
            PageSize = 100
        });

        Assert.All(bySubject.Items, s => Assert.Equal(seeded.SubjectId, s.SubjectId));
        Assert.All(byAuthor.Items, s => Assert.Equal(seeded.CreatedBy, s.CreatedBy));
    }
}
