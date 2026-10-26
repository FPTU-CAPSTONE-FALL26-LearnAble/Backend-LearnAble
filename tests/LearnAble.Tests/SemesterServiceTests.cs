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

public class SemesterServiceTests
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

    private static SemesterService CreateService(LearnAbleDbContext context) =>
        new(new SemesterRepository(context), new UniversityRepository(context));

    private static CreateSemesterRequest CreateRequest(string code = "ZZ99") =>
        new(code, "Probe Semester", "2029-2030", new DateOnly(2029, 9, 1), new DateOnly(2029, 12, 31));

    [Fact]
    public async Task CreateAsync_Should_Add_Semester_As_Planned()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var result = await service.CreateAsync(CreateRequest());

        Assert.Equal("ZZ99", result.SemesterCode);
        Assert.Equal(LearnAble.BE.Services.Enums.SemesterStatus.Planned, result.Status);
        Assert.Equal(new DateOnly(2029, 9, 1), result.StartDate);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_EndDate_Not_After_StartDate()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateSemesterRequest(
            "ZZ98", "Bad dates", "2029-2030", new DateOnly(2029, 9, 1), new DateOnly(2029, 9, 1));

        await Assert.ThrowsAsync<InvalidRequestException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Already_Exists()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Semesters.FirstAsync();

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(CreateRequest(seeded.SemesterCode)));
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Change_Code()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(CreateRequest());

        var updated = await service.UpdateAsync(created.SemesterId, new UpdateSemesterRequest(
            "Renamed", "2030-2031", new DateOnly(2030, 1, 6), new DateOnly(2030, 5, 2)));
        var reloaded = await service.GetByIdAsync(created.SemesterId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Renamed", reloaded.SemesterName);
        Assert.Equal("2030-2031", reloaded.AcademicYear);
        Assert.Equal("ZZ99", reloaded.SemesterCode);
    }

    [Fact]
    public async Task UpdateAsync_Should_Throw_On_Bad_Date_Range()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(CreateRequest());

        var request = new UpdateSemesterRequest(
            "Renamed", "2030-2031", new DateOnly(2030, 5, 2), new DateOnly(2030, 1, 6));

        await Assert.ThrowsAsync<InvalidRequestException>(() => service.UpdateAsync(created.SemesterId, request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new UpdateSemesterRequest("x", "2029-2030", new DateOnly(2029, 1, 1), new DateOnly(2029, 5, 1));

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task Start_Then_Close_Should_Move_Through_The_Lifecycle()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var created = await service.CreateAsync(CreateRequest());

        Assert.True(await service.StartAsync(created.SemesterId));
        Assert.Equal(LearnAble.BE.Services.Enums.SemesterStatus.Ongoing, (await service.GetByIdAsync(created.SemesterId))!.Status);

        Assert.True(await service.CloseAsync(created.SemesterId));
        Assert.Equal(LearnAble.BE.Services.Enums.SemesterStatus.Closed, (await service.GetByIdAsync(created.SemesterId))!.Status);
    }

    [Fact]
    public async Task StartAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.StartAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Status_And_AcademicYear()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var ongoing = await service.GetAllAsync(new SemesterQueryParameters
        {
            Status = LearnAble.BE.Services.Enums.SemesterStatus.Ongoing,
            PageSize = 100
        });
        var byYear = await service.GetAllAsync(new SemesterQueryParameters
        {
            AcademicYear = "2026-2027",
            PageSize = 100
        });

        // The seed has exactly one Ongoing semester (Fall 2026).
        Assert.Equal(1, ongoing.TotalCount);
        Assert.All(byYear.Items, s => Assert.Equal("2026-2027", s.AcademicYear));
    }
}
