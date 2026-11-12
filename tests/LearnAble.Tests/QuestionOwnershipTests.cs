using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class QuestionOwnershipTests
{
    private sealed record Scope(Guid? UniversityId, Guid? UserId, string? Role) : IUniversityContext
    {
        public bool IsSystemAdministrator => false;
        public bool EnforceQuestionOwnership => true;
    }

    [Theory]
    [InlineData("Lecturer", true, true, 1)]
    [InlineData("Lecturer", false, true, 0)]
    [InlineData("Lecturer", true, false, 0)]
    [InlineData("Examiner", true, true, 0)]
    [InlineData("Student", true, true, 0)]
    [InlineData(null, true, true, 0)]
    public async Task SourceQuestionAndChildrenAreVisibleOnlyToTheirLecturer(
        string? role,
        bool owner,
        bool sameUniversity,
        int count
    )
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var university = Guid.NewGuid();
        var creator = Guid.NewGuid();
        var subject = new Subject
        {
            UniversityId = university
        };
        var topic = new Topic
        {
            Subject = subject
        };
        var question = new Question
        {
            Topic = topic,
            CreatedBy = creator
        };
        var option = new QuestionOption
        {
            Question = question
        };
        await using (var seed = new LearnAbleDbContext(options))
        {
            seed.AddRange(subject, topic, question, option, new QuestionAudio { Question = question }, new QuestionOptionAudio { QuestionOption = option }, new QuestionAudioGeneration { Question = question });
            await seed.SaveChangesAsync();
        }

        await using var db = new LearnAbleDbContext(options, new Scope(sameUniversity ? university : Guid.NewGuid(), owner ? creator : Guid.NewGuid(), role));
        Assert.Equal(count, await db.Questions.CountAsync());
        Assert.Equal(count, await db.QuestionOptions.CountAsync());
        Assert.Equal(count, await db.QuestionAudios.CountAsync());
        Assert.Equal(count, await db.QuestionOptionAudios.CountAsync());
        Assert.Equal(count, await db.QuestionAudioGenerations.CountAsync());
        Assert.Equal(count == 1, await db.Questions.AnyAsync(q => q.QuestionId == question.QuestionId));
    }
}
