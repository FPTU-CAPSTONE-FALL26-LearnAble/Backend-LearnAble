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

public class UniversityServiceTests
{
    private static async Task<LearnAbleDbContext> CreateContextAsync()
    {
        var context = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }

    private static UniversityService CreateService(LearnAbleDbContext context) => new(new UniversityRepository(context));

    [Fact]
    public async Task CreateAsync_Should_Add_An_Active_University()
    {
        await using var context = await CreateContextAsync();
        var created = await CreateService(context).CreateAsync(new CreateUniversityRequest(
            "TESTU", "Test University", "TU", "Test University", null, null, null, "testu", "testu.edu.vn", null));

        Assert.Equal(LearnAble.BE.Services.Enums.UniversityStatus.Active, created.Status);
        Assert.Equal("TESTU", created.Code);
    }

    [Fact]
    public async Task CreateAsync_AllowsMultipleUniversitiesWithoutOptionalFields()
    {
        await using var context = await CreateContextAsync();
        var service = CreateService(context);
        var first = await service.CreateAsync(new CreateUniversityRequest(
            "OPT1", "First University", "O1", null, null, null, null, null, null, null));
        var second = await service.CreateAsync(new CreateUniversityRequest(
            "OPT2", "Second University", "O2", " ", null, null, null, " ", " ", null));

        Assert.Null(first.NameEn);
        Assert.Null(second.Subdomain);
        Assert.Null(second.EmailDomain);
        Assert.Equal(2, await context.Universities.CountAsync(u => u.Code == "OPT1" || u.Code == "OPT2"));
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicateProvidedSubdomain()
    {
        await using var context = await CreateContextAsync();
        var service = CreateService(context);
        await service.CreateAsync(new CreateUniversityRequest(
            "OPT1", "First University", "O1", null, null, null, null, "unique", null, null));

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(new CreateUniversityRequest(
            "OPT2", "Second University", "O2", null, null, null, null, "UNIQUE", null, null)));
    }

    [Fact]
    public async Task CreateAsync_Should_Reject_A_Duplicate_Code()
    {
        await using var context = await CreateContextAsync();
        var seeded = await context.Universities.FirstAsync();

        await Assert.ThrowsAsync<DuplicateCodeException>(() => CreateService(context).CreateAsync(new CreateUniversityRequest(
            seeded.Code, "Other", "O", "Other", null, null, null, "other", "other.edu.vn", null)));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateContextAsync();
        var service = CreateService(context);
        var seeded = await context.Universities.FirstAsync();

        Assert.True(await service.DeactivateAsync(seeded.UniversityId));
        Assert.Equal(LearnAble.BE.Services.Enums.UniversityStatus.Inactive, (await service.GetByIdAsync(seeded.UniversityId))!.Status);
        Assert.True(await service.ActivateAsync(seeded.UniversityId));
        Assert.Equal(LearnAble.BE.Services.Enums.UniversityStatus.Active, (await service.GetByIdAsync(seeded.UniversityId))!.Status);
    }
}
