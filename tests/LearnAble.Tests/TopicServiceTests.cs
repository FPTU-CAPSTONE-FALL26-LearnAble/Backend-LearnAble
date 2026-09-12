using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class TopicServiceTests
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

    private static TopicService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<Topic>(context),
            new GenericRepository<Subject>(context),
            new GenericRepository<Syllabus>(context));

    [Fact]
    public async Task CreateAsync_Should_Add_Topic()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();

        var result = await service.CreateAsync(
            new CreateTopicRequest(subject.SubjectId, null, "T99", "Probe Topic", "desc", 9));

        Assert.Equal(subject.SubjectId, result.SubjectId);
        Assert.Equal("T99", result.TopicCode);
        Assert.Equal((short)9, result.DisplayOrder);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Subject_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateTopicRequest(Guid.NewGuid(), null, "T99", "Orphan", null, 1);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Syllabus_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();

        var request = new CreateTopicRequest(subject.SubjectId, Guid.NewGuid(), "T99", "Bad syllabus", null, 1);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Code_Duplicated_Within_Same_Subject()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Topics.FirstAsync(t => t.TopicCode != null);

        var request = new CreateTopicRequest(seeded.SubjectId, null, seeded.TopicCode, "Clash", null, 5);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_Same_Code_Under_A_Different_Subject()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Topics.FirstAsync(t => t.TopicCode != null);

        // Every seeded topic uses the same code, so pick a subject that does not have it yet.
        var subjectsUsingCode = await context.Topics
            .Where(t => t.TopicCode == seeded.TopicCode)
            .Select(t => t.SubjectId)
            .ToListAsync();
        var otherSubject = await context.Subjects.FirstAsync(s => !subjectsUsingCode.Contains(s.SubjectId));

        // Unique is (subject_id, topic_code), not the code alone.
        var result = await service.CreateAsync(
            new CreateTopicRequest(otherSubject.SubjectId, null, seeded.TopicCode, "Reused code", null, 5));

        Assert.Equal(seeded.TopicCode, result.TopicCode);
        Assert.Equal(otherSubject.SubjectId, result.SubjectId);
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_Multiple_Topics_Without_A_Code()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();

        // topic_code is optional and Postgres treats NULLs as distinct,
        // so several code-less topics may share one subject.
        var first = await service.CreateAsync(new CreateTopicRequest(subject.SubjectId, null, null, "No code A", null, 20));
        var second = await service.CreateAsync(new CreateTopicRequest(subject.SubjectId, null, null, "No code B", null, 21));

        Assert.Null(first.TopicCode);
        Assert.Null(second.TopicCode);
        Assert.NotEqual(first.TopicId, second.TopicId);
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Name_And_DisplayOrder()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var created = await service.CreateAsync(
            new CreateTopicRequest(subject.SubjectId, null, "T99", "Before", null, 9));

        var updated = await service.UpdateAsync(created.TopicId, new UpdateTopicRequest("After", "desc", 3));
        var reloaded = await service.GetByIdAsync(created.TopicId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("After", reloaded.TopicName);
        Assert.Equal((short)3, reloaded.DisplayOrder);
        Assert.Equal("T99", reloaded.TopicCode);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateTopicRequest("x", null, 1)));
    }

    [Fact]
    public async Task Deactivate_Then_Activate_Should_Round_Trip()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Topics.FirstAsync();

        Assert.True(await service.DeactivateAsync(seeded.TopicId));
        Assert.False((await service.GetByIdAsync(seeded.TopicId))!.IsActive);

        Assert.True(await service.ActivateAsync(seeded.TopicId));
        Assert.True((await service.GetByIdAsync(seeded.TopicId))!.IsActive);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Subject_And_Sort_By_DisplayOrder()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.Topics.FirstAsync();

        var result = await service.GetAllAsync(new TopicQueryParameters
        {
            SubjectId = seeded.SubjectId,
            PageSize = 100
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, t => Assert.Equal(seeded.SubjectId, t.SubjectId));
        Assert.Equal(result.Items.Select(t => t.DisplayOrder).OrderBy(x => x),
            result.Items.Select(t => t.DisplayOrder));
    }
}
