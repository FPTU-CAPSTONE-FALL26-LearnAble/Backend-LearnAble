using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class QuestionOptionServiceTests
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

    private static QuestionOptionService CreateService(LearnAbleDbContext context) =>
        new(new QuestionOptionRepository(context), new QuestionRepository(context), ServiceTestDependencies.Audio(context), new ExamAuthoringRepository(context));

    /// <summary>A seeded question that already has options, plus the next free display order.</summary>
    private static async Task<(Guid QuestionId, short FreeOrder)> GetQuestionWithOptionsAsync(LearnAbleDbContext context)
    {
        var question = await context.Questions.Include(q => q.Options).FirstAsync(q => q.Options.Count > 0);
        var freeOrder = (short)(question.Options.Max(o => o.DisplayOrder) + 1);
        return (question.QuestionId, freeOrder);
    }

    [Fact]
    public async Task CreateAsync_Should_Add_Option()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (questionId, freeOrder) = await GetQuestionWithOptionsAsync(context);

        var result = await service.CreateAsync(
            new CreateQuestionOptionRequest(questionId, "A brand new option", false, freeOrder));

        Assert.Equal(questionId, result.QuestionId);
        Assert.Equal("A brand new option", result.Content);
        Assert.Equal(freeOrder, result.DisplayOrder);
        Assert.False(result.IsCorrect);
        Assert.NotNull(await context.QuestionOptions.FindAsync(result.OptionId));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Question_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new CreateQuestionOptionRequest(Guid.NewGuid(), "Orphan option", false, 1);

        await Assert.ThrowsAsync<QuestionNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_DisplayOrder_Already_Used()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var question = await context.Questions.Include(q => q.Options).FirstAsync(q => q.Options.Count > 0);
        var takenOrder = question.Options.Min(o => o.DisplayOrder);

        var request = new CreateQuestionOptionRequest(question.QuestionId, "Clashing option", false, takenOrder);

        await Assert.ThrowsAsync<DuplicateDisplayOrderException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_Option()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.QuestionOptions.FirstAsync();

        var result = await service.GetByIdAsync(seeded.OptionId);

        Assert.NotNull(result);
        Assert.Equal(seeded.OptionId, result.OptionId);
        Assert.Equal(seeded.Content, result.Content);
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_Null_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateAsync_Should_Update_Fields()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (questionId, freeOrder) = await GetQuestionWithOptionsAsync(context);
        var created = await service.CreateAsync(
            new CreateQuestionOptionRequest(questionId, "Before", false, freeOrder));

        var updated = await service.UpdateAsync(created.OptionId,
            new UpdateQuestionOptionRequest("After", true, freeOrder));
        var reloaded = await service.GetByIdAsync(created.OptionId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal("After", reloaded.Content);
        Assert.True(reloaded.IsCorrect);
    }

    [Fact]
    public async Task UpdateAsync_Should_Throw_When_Moving_To_A_Taken_DisplayOrder()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var question = await context.Questions.Include(q => q.Options).FirstAsync(q => q.Options.Count > 1);
        var target = question.Options.OrderBy(o => o.DisplayOrder).First();
        var moving = question.Options.OrderBy(o => o.DisplayOrder).Skip(1).First();

        var request = new UpdateQuestionOptionRequest(moving.Content, moving.IsCorrect, target.DisplayOrder);

        await Assert.ThrowsAsync<DuplicateDisplayOrderException>(() => service.UpdateAsync(moving.OptionId, request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        var request = new UpdateQuestionOptionRequest("x", false, 9);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task DeleteAsync_Should_Remove_The_Row()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var (questionId, freeOrder) = await GetQuestionWithOptionsAsync(context);
        var created = await service.CreateAsync(
            new CreateQuestionOptionRequest(questionId, "Temporary option", false, freeOrder));

        var deleted = await service.DeleteAsync(created.OptionId);

        Assert.True(deleted);
        Assert.Null(await service.GetByIdAsync(created.OptionId));
        Assert.Null(await context.QuestionOptions.FindAsync(created.OptionId));
    }

    [Fact]
    public async Task DeleteAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Question_And_Sort_By_DisplayOrder()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var question = await context.Questions.Include(q => q.Options).FirstAsync(q => q.Options.Count > 1);

        var result = await service.GetAllAsync(new QuestionOptionQueryParameters
        {
            QuestionId = question.QuestionId,
            PageSize = 50
        });

        Assert.Equal(question.Options.Count, result.TotalCount);
        Assert.All(result.Items, o => Assert.Equal(question.QuestionId, o.QuestionId));
        Assert.Equal(result.Items.Select(o => o.DisplayOrder).OrderBy(x => x),
            result.Items.Select(o => o.DisplayOrder));
    }
}
