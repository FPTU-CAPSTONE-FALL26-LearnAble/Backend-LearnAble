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

public class LearningMaterialServiceTests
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

    private static LearningMaterialService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<LearningMaterial>(context), new GenericRepository<Topic>(context));

    private static CreateLearningMaterialRequest CreateRequest(Guid topicId, Guid lecturerId) =>
        new(topicId, "Probe material", "desc", MaterialType.DOCX,
            "https://cdn.learnable.edu.vn/materials/probe.docx", "probe.docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            1_024_000, null, lecturerId, UserRole.Lecturer);

    [Fact]
    public async Task CreateAsync_Should_Start_As_Draft_With_Pipeline_Flags_Unset()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var topic = await context.Topics.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);

        var result = await service.CreateAsync(CreateRequest(topic.TopicId, lecturer.UserId));

        Assert.Equal(topic.TopicId, result.TopicId);
        Assert.Equal(lecturer.UserId, result.UploadedBy);
        Assert.Equal(UserRole.Lecturer, result.UploaderRole);
        Assert.Equal(MaterialStatus.Draft, result.Status);
        // The pipeline owns these, not the caller.
        Assert.Equal(OcrStatus.Pending, result.OcrStatus);
        Assert.False(result.IsTtsReady);
        Assert.False(result.IsIndexed);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Topic_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => service.CreateAsync(CreateRequest(Guid.NewGuid(), lecturer.UserId)));
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_Several_Materials_On_One_Topic()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var topic = await context.Topics.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);

        // learning_material has no unique constraint at all.
        var first = await service.CreateAsync(CreateRequest(topic.TopicId, lecturer.UserId));
        var second = await service.CreateAsync(CreateRequest(topic.TopicId, lecturer.UserId));

        Assert.NotEqual(first.MaterialId, second.MaterialId);
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Touch_Pipeline_Flags()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.LearningMaterials.FirstAsync(m => m.OcrStatus == OcrStatus.Done);

        var updated = await service.UpdateAsync(seeded.MaterialId, new UpdateLearningMaterialRequest(
            "Renamed", "new desc", MaterialType.TEXT, "https://cdn.learnable.edu.vn/x.txt",
            "x.txt", "text/plain", 512, null));
        var reloaded = await service.GetByIdAsync(seeded.MaterialId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("Renamed", reloaded.Title);
        Assert.Equal(MaterialType.TEXT, reloaded.MaterialType);
        Assert.Equal(OcrStatus.Done, reloaded.OcrStatus);          // untouched
        Assert.Equal(seeded.IsIndexed, reloaded.IsIndexed);        // untouched
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new UpdateLearningMaterialRequest(
            "x", null, MaterialType.PDF, "https://x/y.pdf", "y.pdf", null, null, null);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task Publish_Then_Archive_Should_Move_Through_The_Lifecycle()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var topic = await context.Topics.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var created = await service.CreateAsync(CreateRequest(topic.TopicId, lecturer.UserId));

        Assert.True(await service.PublishAsync(created.MaterialId));
        Assert.Equal(MaterialStatus.Published, (await service.GetByIdAsync(created.MaterialId))!.Status);

        Assert.True(await service.ArchiveAsync(created.MaterialId));
        Assert.Equal(MaterialStatus.Archived, (await service.GetByIdAsync(created.MaterialId))!.Status);
    }

    [Fact]
    public async Task PublishAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.PublishAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Status_And_MaterialType()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var published = await service.GetAllAsync(new LearningMaterialQueryParameters
        {
            Status = MaterialStatus.Published,
            PageSize = 100
        });
        var pdfs = await service.GetAllAsync(new LearningMaterialQueryParameters
        {
            MaterialType = MaterialType.PDF,
            PageSize = 100
        });

        Assert.All(published.Items, m => Assert.Equal(MaterialStatus.Published, m.Status));
        Assert.All(pdfs.Items, m => Assert.Equal(MaterialType.PDF, m.MaterialType));
        Assert.True(published.TotalCount > 0);
    }

    [Fact]
    public async Task GetAllAsync_Should_Sort_By_UploadedAt_Descending_By_Default()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var topic = await context.Topics.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        await service.CreateAsync(CreateRequest(topic.TopicId, lecturer.UserId));

        var result = await service.GetAllAsync(new LearningMaterialQueryParameters { PageSize = 100 });

        Assert.Equal(result.Items.Select(m => m.UploadedAt).OrderByDescending(x => x),
            result.Items.Select(m => m.UploadedAt));
    }
}
