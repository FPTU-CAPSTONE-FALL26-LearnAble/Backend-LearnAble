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

public class CurriculumServiceTests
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

    private static CurriculumService CreateService(LearnAbleDbContext context) =>
        new(new CurriculumRepository(context), new MajorRepository(context));

    private static CreateCurriculumRequest CreateRequest(Guid majorId, string code = "ZZ-K99") =>
        new(majorId, code, "Zoology Curriculum", "1.0", 2025,
            new DateOnly(2025, 9, 1), new DateOnly(2029, 9, 1), 145);

    [Fact]
    public async Task CreateAsync_Should_Add_Curriculum_As_Draft()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();

        var result = await service.CreateAsync(CreateRequest(major.MajorId));

        Assert.Equal(major.MajorId, result.MajorId);
        Assert.Equal("ZZ-K99", result.CurriculumCode);
        Assert.Equal(LearnAble.BE.Services.Enums.CurriculumStatus.Draft, result.Status);
        Assert.Null(result.ApprovedBy);
        Assert.Null(result.ApprovedAt);
        Assert.Equal((short)145, result.TotalCredits);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Major_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(CreateRequest(Guid.NewGuid())));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Already_Exists()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();
        var seeded = await context.Curriculums.FirstAsync();

        await Assert.ThrowsAsync<DuplicateCodeException>(
            () => service.CreateAsync(CreateRequest(major.MajorId, seeded.CurriculumCode)));
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Editable_Fields_Only()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();
        var created = await service.CreateAsync(CreateRequest(major.MajorId));

        var updated = await service.UpdateAsync(created.CurriculumId,
            new UpdateCurriculumRequest("Renamed Curriculum", "2.0", null, null, 150));
        var reloaded = await service.GetByIdAsync(created.CurriculumId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Renamed Curriculum", reloaded.CurriculumName);
        Assert.Equal("2.0", reloaded.Version);
        Assert.Equal((short)150, reloaded.TotalCredits);
        Assert.Equal("ZZ-K99", reloaded.CurriculumCode);          // code not editable
        Assert.Equal((short)2025, reloaded.IntakeYear);           // intake year not editable
    }

    [Fact]
    public async Task ApproveAsync_Should_Activate_And_Record_Approver()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();
        var admin = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Admin);
        var created = await service.CreateAsync(CreateRequest(major.MajorId));

        var approved = await service.ApproveAsync(created.CurriculumId, admin.UserId);
        var reloaded = await service.GetByIdAsync(created.CurriculumId);

        Assert.True(approved);
        Assert.NotNull(reloaded);
        Assert.Equal(LearnAble.BE.Services.Enums.CurriculumStatus.Active, reloaded.Status);
        Assert.Equal(admin.UserId, reloaded.ApprovedBy);
        Assert.NotNull(reloaded.ApprovedAt);
    }

    [Fact]
    public async Task ApproveAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.ApproveAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task ArchiveAsync_Should_Set_Status_To_Archived()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();
        var created = await service.CreateAsync(CreateRequest(major.MajorId));

        Assert.True(await service.ArchiveAsync(created.CurriculumId));
        Assert.Equal(LearnAble.BE.Services.Enums.CurriculumStatus.Archived, (await service.GetByIdAsync(created.CurriculumId))!.Status);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Status_And_IntakeYear()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();
        var created = await service.CreateAsync(CreateRequest(major.MajorId));

        var drafts = await service.GetAllAsync(new CurriculumQueryParameters
        {
            Status = LearnAble.BE.Services.Enums.CurriculumStatus.Draft,
            IntakeYear = 2025,
            PageSize = 100
        });

        Assert.Equal(1, drafts.TotalCount);
        Assert.Equal(created.CurriculumId, drafts.Items[0].CurriculumId);
    }
}
