using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class SpecializationServiceTests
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

    private static SpecializationService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<Specialization>(context), new GenericRepository<Major>(context));

    [Fact]
    public async Task CreateAsync_Should_Add_Active_Specialization()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();

        var result = await service.CreateAsync(
            new CreateSpecializationRequest(major.MajorId, "ZZ_TRK", "New Track", "desc"));

        Assert.Equal(major.MajorId, result.MajorId);
        Assert.Equal("ZZ_TRK", result.SpecializationCode);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Major_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateSpecializationRequest(Guid.NewGuid(), "ZZ_TRK", "New Track", null);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Duplicated_Within_Same_Major()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Specializations.FirstAsync();

        var request = new CreateSpecializationRequest(seeded.MajorId, seeded.SpecializationCode, "Another name", null);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_Same_Code_Under_A_Different_Major()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Specializations.FirstAsync();
        var otherMajor = await context.Majors.FirstAsync(m => m.MajorId != seeded.MajorId);

        // The unique constraint is (major_id, specialization_code), not the code alone.
        var result = await service.CreateAsync(
            new CreateSpecializationRequest(otherMajor.MajorId, seeded.SpecializationCode, "Reused code", null));

        Assert.Equal(seeded.SpecializationCode, result.SpecializationCode);
        Assert.Equal(otherMajor.MajorId, result.MajorId);
        Assert.NotEqual(seeded.SpecializationId, result.SpecializationId);
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Name_Only()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();
        var created = await service.CreateAsync(
            new CreateSpecializationRequest(major.MajorId, "ZZ_TRK", "New Track", null));

        var updated = await service.UpdateAsync(created.SpecializationId,
            new UpdateSpecializationRequest("Renamed Track", "desc"));
        var reloaded = await service.GetByIdAsync(created.SpecializationId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Renamed Track", reloaded.SpecializationName);
        Assert.Equal("ZZ_TRK", reloaded.SpecializationCode);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateSpecializationRequest("x", null)));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Specializations.FirstAsync();

        Assert.True(await service.DeactivateAsync(seeded.SpecializationId));
        Assert.False((await service.GetByIdAsync(seeded.SpecializationId))!.IsActive);

        Assert.True(await service.ActivateAsync(seeded.SpecializationId));
        Assert.True((await service.GetByIdAsync(seeded.SpecializationId))!.IsActive);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Major()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var major = await context.Majors.FirstAsync();

        var result = await service.GetAllAsync(new SpecializationQueryParameters
        {
            MajorId = major.MajorId,
            PageSize = 100
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, s => Assert.Equal(major.MajorId, s.MajorId));
    }
}
