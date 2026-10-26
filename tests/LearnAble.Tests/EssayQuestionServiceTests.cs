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

public class EssayQuestionServiceTests
{
    private static async Task<LearnAbleDbContext> CreateContextAsync()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var context = new LearnAbleDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }

    private static QuestionService Questions(LearnAbleDbContext context) =>
        new(new QuestionRepository(context), new TopicRepository(context), new QuestionAccess());
    private static QuestionOptionService Options(LearnAbleDbContext context) =>
        new(new QuestionOptionRepository(context), new QuestionRepository(context), ServiceTestDependencies.Audio(context), new ExamAuthoringRepository(context));

    private static async Task<QuestionDto> CreateQuestionAsync(LearnAbleDbContext context, QuestionType type)
    {
        var topic = await context.Topics.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        return await Questions(context).CreateAsync(new CreateQuestionRequest(topic.TopicId,
            "Explain the concept with an example.", LearnAble.BE.Services.Mappings.EnumMapping.ToContract(type), LearnAble.BE.Services.Enums.QuestionDifficulty.Medium, null,
            5m, LearnAble.BE.Services.Enums.QuestionSourceType.Manual, lecturer.UserId, LearnAble.BE.Services.Enums.UserRole.Lecturer,ExamTypeId:LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId));
    }

    private static UpdateQuestionRequest Update(QuestionType type) =>
        new("Updated question", LearnAble.BE.Services.Mappings.EnumMapping.ToContract(type), LearnAble.BE.Services.Enums.QuestionDifficulty.Medium, null, 5m,ExamTypeId:LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId);

    [Fact]
    public async Task Essay_Can_Be_Created_Read_Filtered_Updated_And_Archived_Without_Options()
    {
        await using var context = await CreateContextAsync();
        var service = Questions(context);
        var created = await CreateQuestionAsync(context, QuestionType.Essay);
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionType.Essay, created.QuestionType);
        Assert.Empty(created.Options);
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionType.Essay, (await service.GetByIdAsync(created.QuestionId))!.QuestionType);
        var page = await service.GetAllAsync(new QuestionQueryParameters { QuestionType = LearnAble.BE.Services.Enums.QuestionType.Essay });
        Assert.Equal(1, page.TotalCount); Assert.Equal(created.QuestionId, Assert.Single(page.Items).QuestionId);
        Assert.True(await service.UpdateAsync(created.QuestionId, Update(QuestionType.Essay)));
        Assert.Equal("Updated question", (await service.GetByIdAsync(created.QuestionId))!.Content);
        Assert.True(await service.ArchiveAsync(created.QuestionId));
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionStatus.Archived, (await service.GetByIdAsync(created.QuestionId))!.Status);
    }

    [Fact]
    public async Task Essay_Rejects_Option_Creation_Without_Saving_It()
    {
        await using var context = await CreateContextAsync();
        var essay = await CreateQuestionAsync(context, QuestionType.Essay);
        await Assert.ThrowsAsync<InvalidRequestException>(() => Options(context).CreateAsync(
            new CreateQuestionOptionRequest(essay.QuestionId, "Not an option", false, 1)));
        Assert.False(await context.QuestionOptions.AnyAsync(o => o.QuestionId == essay.QuestionId));
    }

    [Fact]
    public async Task Legacy_Option_On_Essay_Cannot_Be_Edited_But_Can_Be_Removed()
    {
        await using var context = await CreateContextAsync();
        var essay = await CreateQuestionAsync(context, QuestionType.Essay);
        // Simulate legacy inconsistent data; normal API creation is blocked.
        var option = new QuestionOption { QuestionId = essay.QuestionId, Content = "legacy", DisplayOrder = 1 };
        context.Add(option); await context.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidRequestException>(() => Options(context).UpdateAsync(
            option.OptionId, new UpdateQuestionOptionRequest("edited", true, 1)));
        Assert.Equal("legacy", option.Content);
        Assert.True(await Options(context).DeleteAsync(option.OptionId));
    }

    [Theory]
    [InlineData(QuestionType.Single)]
    [InlineData(QuestionType.Multiple)]
    public async Task Conversion_To_Essay_With_Options_Is_Rejected_Until_Options_Are_Removed(QuestionType type)
    {
        await using var context = await CreateContextAsync();
        var question = await CreateQuestionAsync(context, type);
        var option = await Options(context).CreateAsync(new CreateQuestionOptionRequest(question.QuestionId, "A", true, 1));
        // Clear tracking so the guard cannot accidentally depend on loaded navigation properties.
        context.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidRequestException>(() => Questions(context).UpdateAsync(question.QuestionId, Update(QuestionType.Essay)));
        Assert.Equal(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(type), (await Questions(context).GetByIdAsync(question.QuestionId))!.QuestionType);
        Assert.True(await context.QuestionOptions.AnyAsync(o => o.OptionId == option.OptionId));
        Assert.True(await Options(context).DeleteAsync(option.OptionId));
        Assert.True(await Questions(context).UpdateAsync(question.QuestionId, Update(QuestionType.Essay)));
        Assert.Empty((await Questions(context).GetByIdAsync(question.QuestionId))!.Options);
    }

    [Theory]
    [InlineData(QuestionType.Single)]
    [InlineData(QuestionType.Multiple)]
    public async Task Empty_Choice_Questions_Can_Be_Converted_To_Essay(QuestionType type)
    {
        await using var context = await CreateContextAsync();
        var question = await CreateQuestionAsync(context, type);
        Assert.True(await Questions(context).UpdateAsync(question.QuestionId, Update(QuestionType.Essay)));
        Assert.Equal(LearnAble.BE.Services.Enums.QuestionType.Essay, (await Questions(context).GetByIdAsync(question.QuestionId))!.QuestionType);
    }

    [Theory]
    [InlineData(QuestionType.Single)]
    [InlineData(QuestionType.Multiple)]
    public async Task Choice_Questions_Still_Allow_Options_After_Conversion_From_Essay(QuestionType type)
    {
        await using var context = await CreateContextAsync();
        var essay = await CreateQuestionAsync(context, QuestionType.Essay);
        Assert.True(await Questions(context).UpdateAsync(essay.QuestionId, Update(type)));
        var option = await Options(context).CreateAsync(new CreateQuestionOptionRequest(essay.QuestionId, "A", true, 1));
        Assert.True(await Options(context).UpdateAsync(option.OptionId, new UpdateQuestionOptionRequest("B", false, 1)));
        Assert.Equal("B", (await Options(context).GetByIdAsync(option.OptionId))!.Content);
    }

    [Fact]
    public async Task Removed_CourseSection_Is_Not_Part_Of_The_Current_Database_Model()
    {
        await using var context = await CreateContextAsync();
        Assert.DoesNotContain(context.Model.GetEntityTypes(), entity => entity.GetTableName() == "course_section");
    }

    [Fact]
    public void QuestionType_Adds_Essay_Without_Changing_Existing_Values()
    {
        Assert.Equal(0, (int)QuestionType.Single);
        Assert.Equal(1, (int)QuestionType.Multiple);
        Assert.Equal(2, (int)QuestionType.Essay);
    }
}
