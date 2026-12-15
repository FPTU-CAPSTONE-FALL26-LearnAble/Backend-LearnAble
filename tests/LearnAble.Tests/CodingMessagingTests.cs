using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CodingMessagingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunsAreScheduledImmediatelyAndGradedSubmissionsOnlyWhenSelected(bool run)
    {
        await using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var repository = new CodingRepository(db);
        var service = new CodingJobService(repository, Mock.Of<IUniversityAccessContext>(), TimeProvider.System,
            Options.Create(new Judge0Settings { Enabled = true }), Options.Create(new CodingMessagingOptions { Provider = "RabbitMq" }));
        var attempt = Guid.NewGuid(); var question = Guid.NewGuid(); var student = Guid.NewGuid(); var university = Guid.NewGuid();
        var operation = Guid.NewGuid();
        var answer = new AnswerPayloadDto(LearnAble.BE.Services.Enums.QuestionType.Coding, null, null, "print(1)", "python3");
        var result = await service.EnqueueAsync(university, student, attempt, true, question, operation, run, answer, 1, 1, true, default);
        await db.SaveChangesAsync();
        Assert.Equal(run ? 1 : 0, await db.Set<CodingJobDispatch>().CountAsync());
        var duplicate = await service.EnqueueAsync(university, student, attempt, true, question, operation, run, answer, 1, 1, true, default);
        Assert.Equal(result.SubmissionId, duplicate.SubmissionId);
        if (!run)
        {
            await service.FinalizeAsync(university, student, attempt, true, question, answer, 1, default);
            await db.SaveChangesAsync();
        }
        Assert.Single(await db.Set<CodingJobDispatch>().ToListAsync());
        var dispatch = await db.Set<CodingJobDispatch>().SingleAsync();
        Assert.Equal(result.SubmissionId, dispatch.SubmissionId);
        Assert.Equal(1, dispatch.StepVersion);
    }

    [Fact]
    public async Task SchedulingNextStepPreservesExecutionTokenAndCreatesNewMessageVersion()
    {
        await using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var repository = new CodingRepository(db);
        var job = new CodingSubmission { Status = CodingJobStatus.Running, SourceCode = "code", NextRunAt = DateTimeOffset.UtcNow };
        repository.Add(job);
        var execution = new CodingExecution { SubmissionId = job.SubmissionId, Token = "saved-judge-token" };
        db.Add(execution);
        repository.Schedule(job); await repository.SaveAsync(default);
        job.NextRunAt = job.NextRunAt.AddSeconds(2);
        repository.Schedule(job); await repository.SaveAsync(default);
        Assert.Equal(2, await db.Set<CodingJobDispatch>().CountAsync());
        Assert.Equal(2, job.StepVersion);
        Assert.Equal("saved-judge-token", (await db.Set<CodingExecution>().SingleAsync()).Token);
    }
}
