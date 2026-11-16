using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PlantUmlSeedTests
{
    [Fact]
    public async Task Five_Practice_Questions_Belong_To_Fpt_Swr302_With_Rubrics_And_Reference_Source()
    {
        await using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        var topic = await db.Topics.Include(t => t.Subject).ThenInclude(s => s.University)
            .Include(t => t.Questions).ThenInclude(q => q.CreatedByUser).SingleAsync(t => t.TopicId == Swr302PlantUmlSeedData.TopicId);
        Assert.Equal("SWR302", topic.Subject.SubjectCode);
        Assert.Equal("FPTU", topic.Subject.University.Code);
        Assert.Equal(5, topic.Questions.Count);
        Assert.All(topic.Questions, q =>
        {
            Assert.Equal(QuestionType.Essay, q.QuestionType);
            Assert.Equal("PlantUml", q.AnswerFormat);
            Assert.Null(q.MaxWords);
            Assert.Equal(QuestionStatus.Active, q.Status);
            Assert.Contains("@startuml", q.Content);
            Assert.Contains("@enduml", q.ReferenceAnswer!);
            Assert.DoesNotContain("\r", q.Content);
            Assert.DoesNotContain("\r", q.ReferenceAnswer!);
            Assert.NotEmpty(q.GradingCriteria!);
            Assert.Equal(topic.Subject.UniversityId, q.CreatedByUser.UniversityId);
            Assert.Equal(UserRole.Lecturer, q.CreatedByUser.Role);
        });
    }
}
