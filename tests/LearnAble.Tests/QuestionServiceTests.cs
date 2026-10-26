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

public class QuestionServiceTests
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

    private static QuestionService CreateService(LearnAbleDbContext context) =>
        new(new QuestionRepository(context), new TopicRepository(context), new QuestionAccess());

    private static async Task<(Guid TopicId, Guid LecturerId)> GetSeededIdsAsync(LearnAbleDbContext context)
    {
        var topic = await context.Topics.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        return (topic.TopicId, lecturer.UserId);
    }

    private static CreateQuestionRequest CreateRequest(Guid topicId, Guid lecturerId, string content = "Sample question?") =>
        new(topicId, content, LearnAble.BE.Services.Enums.QuestionType.Single, LearnAble.BE.Services.Enums.QuestionDifficulty.Hard, null, 2.50m,
            LearnAble.BE.Services.Enums.QuestionSourceType.Manual, lecturerId, LearnAble.BE.Services.Enums.UserRole.Lecturer,ExamTypeId:LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId);

    [Fact]
    public async Task CreateAsync_Should_Add_Question_As_Draft_And_Map_Fields()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (topicId, lecturerId) = await GetSeededIdsAsync(context);

        var request = CreateRequest(topicId, lecturerId);
        var result = await service.CreateAsync(request);

        Assert.Equal(request.Content, result.Content);
        Assert.Equal(topicId, result.TopicId);
        Assert.Equal(lecturerId, result.CreatedBy);
        Assert.Equal(LearnAble.BE.Services.Enums.UserRole.Lecturer, result.CreatorRole);
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionDifficulty.Hard, result.Difficulty);
        Assert.Equal(2.50m, result.DefaultScore);
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionStatus.Draft, result.Status);

        var entity = await context.Questions.FindAsync(result.QuestionId);
        Assert.NotNull(entity);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Topic_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (_, lecturerId) = await GetSeededIdsAsync(context);

        var request = CreateRequest(Guid.NewGuid(), lecturerId);

        await Assert.ThrowsAsync<TopicNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_Question_With_Its_Options()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        // Seeded question #1 has 3 options.
        var seeded = await context.Questions.Include(q => q.Options)
            .FirstAsync(q => q.Options.Count > 0);

        var result = await service.GetByIdAsync(seeded.QuestionId);

        Assert.NotNull(result);
        Assert.Equal(seeded.QuestionId, result.QuestionId);
        Assert.Equal(seeded.Options.Count, result.Options.Count);
        Assert.Equal(result.Options.OrderBy(o => o.DisplayOrder).Select(o => o.DisplayOrder),
            result.Options.Select(o => o.DisplayOrder));
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_Null_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateAsync_Should_Update_Editable_Fields()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (topicId, lecturerId) = await GetSeededIdsAsync(context);
        var created = await service.CreateAsync(CreateRequest(topicId, lecturerId));

        var request = new UpdateQuestionRequest("Updated content?", LearnAble.BE.Services.Enums.QuestionType.Multiple,
            LearnAble.BE.Services.Enums.QuestionDifficulty.Medium, "audio hint", 5.00m,ExamTypeId:LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId);

        var updated = await service.UpdateAsync(created.QuestionId, request);
        var reloaded = await service.GetByIdAsync(created.QuestionId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal(request.Content, reloaded.Content);
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionType.Multiple, reloaded.QuestionType);
        Assert.Equal("audio hint", reloaded.AudioHintText);
        Assert.Equal(5.00m, reloaded.DefaultScore);
        Assert.True(reloaded.UpdatedAt > created.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new UpdateQuestionRequest("x", LearnAble.BE.Services.Enums.QuestionType.Single, LearnAble.BE.Services.Enums.QuestionDifficulty.Easy, null, 1.00m,ExamTypeId:LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task ArchiveAsync_Should_Set_Status_To_Archived()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (topicId, lecturerId) = await GetSeededIdsAsync(context);
        var created = await service.CreateAsync(CreateRequest(topicId, lecturerId));

        var archived = await service.ArchiveAsync(created.QuestionId);
        var reloaded = await service.GetByIdAsync(created.QuestionId);

        Assert.True(archived);
        Assert.NotNull(reloaded);
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionStatus.Archived, reloaded.Status);
    }

    [Fact]
    public async Task ArchiveAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.ArchiveAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Topic_And_Page()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (topicId, lecturerId) = await GetSeededIdsAsync(context);
        await service.CreateAsync(CreateRequest(topicId, lecturerId, "Extra question for this topic?"));

        var result = await service.GetAllAsync(new QuestionQueryParameters
        {
            TopicId = topicId,
            PageNumber = 1,
            PageSize = 50
        });

        Assert.All(result.Items, q => Assert.Equal(topicId, q.TopicId));
        Assert.Contains(result.Items, q => q.Content == "Extra question for this topic?");
    }

    [Fact]
    public async Task GetAllAsync_Should_Search_By_Content()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (topicId, lecturerId) = await GetSeededIdsAsync(context);
        var marker = Guid.NewGuid().ToString("N");
        await service.CreateAsync(CreateRequest(topicId, lecturerId, $"Question about {marker}?"));

        var result = await service.GetAllAsync(new QuestionQueryParameters { SearchTerm = marker });

        Assert.Equal(1, result.TotalCount);
        Assert.Contains(marker, result.Items[0].Content);
    }
}
