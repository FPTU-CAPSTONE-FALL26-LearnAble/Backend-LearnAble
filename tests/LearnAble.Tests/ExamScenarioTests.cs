using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Extensions;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamScenarioTests
{
    [Fact]
    public async Task EditingAndRemovingScenarioInvalidatesPendingAudio()
    {
        var paper = new ExamPaper { Scenario = "New text", ScenarioSnapshot = "old snapshot" };
        var job = new ExamPaperScenarioAudioGeneration
        {
            ExamPaperId = paper.ExamPaperId,
            SourceHash = AudioGenerationText.Hash("Old text"),
            Status = "Processing",
            LockedUntil = DateTimeOffset.UtcNow.AddMinutes(5)
        };
        var repo = new Mock<IExamPaperScenarioRepository>();
        repo.Setup(x => x.JobAsync(paper.ExamPaperId, default)).ReturnsAsync(job);
        var service = new ExamPaperScenarioService(repo.Object, Mock.Of<IUniversityAccessContext>(), new FakeAudioStorage(), TimeProvider.System);
        var previous = job.Revision;
        await service.QueueAsync(paper, default);
        Assert.NotEqual(previous, job.Revision);
        Assert.Null(job.LockedUntil);
        Assert.Null(paper.ScenarioSnapshot);
        Assert.Equal("Pending", job.Status);
        var sameTextRevision = job.Revision;
        await service.QueueAsync(paper, default);
        Assert.Equal(sameTextRevision, job.Revision);
        paper.Scenario = "";
        await service.QueueAsync(paper, default);
        Assert.Equal("Cancelled", job.Status);
        Assert.Null(paper.Scenario);
    }

    [Fact]
    public async Task ScenarioWorkerStoresAudioAndDiscardsAnOutdatedClaim()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        Guid paperId;
        await using (var db = new LearnAbleDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var subject = await db.Subjects.FirstAsync();
            var type = await db.ExamTypes.FirstAsync();
            var semester = await db.Semesters.FirstAsync();
            var lecturer = await db.AppUsers.FirstAsync(x => x.Role == LearnAble.BE.Repositories.Enums.UserRole.Lecturer);
            var exam = new ExamSubject { SubjectId = subject.SubjectId, ExamTypeId = type.ExamTypeId, SemesterId = semester.SemesterId, CreatedBy = lecturer.UserId };
            var paper = new ExamPaper { ExamSubject = exam, Scenario = "A shared scenario." };
            db.Add(paper);
            db.Add(new ExamPaperScenarioAudioGeneration { ExamPaperId = paper.ExamPaperId, SourceHash = AudioGenerationText.Hash(paper.Scenario) });
            await db.SaveChangesAsync(); paperId = paper.ExamPaperId;
        }
        var storage = new FakeAudioStorage();
        var tts = new FakeTtsClient();
        await using var provider = WorkerServices(options);
        using var worker = new ScenarioAudioWorker(provider.GetRequiredService<IServiceScopeFactory>(), tts, storage,
            Options.Create(new S3AudioSettings { BucketName = "test", KeyPrefix = "audio" }),
            Options.Create(new TtsSettings { Enabled = true }), TimeProvider.System, NullLogger<ScenarioAudioWorker>.Instance);
        Assert.True(await worker.RunOnceAsync(default));
        Assert.Single(tts.Texts);
        // A second pass must use a fresh scope, even when there is nothing to claim.
        Assert.False(await worker.RunOnceAsync(default));
        await using (var db = new LearnAbleDbContext(options))
        {
            var audio = await db.Set<ExamPaperScenarioAudio>().SingleAsync();
            Assert.True(storage.Objects.ContainsKey(audio.ObjectKey));
            Assert.Equal("Ready", (await db.Set<ExamPaperScenarioAudioGeneration>().SingleAsync()).Status);
            var job = await db.Set<ExamPaperScenarioAudioGeneration>().SingleAsync();
            job.Status = "Pending"; job.Revision = Guid.NewGuid();
            await db.SaveChangesAsync();
        }
        await using var first = new ScenarioAudioWorkerRepository(options);
        var claim = await first.ClaimAsync(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5), default);
        Assert.NotNull(claim);
        await using (var db = new LearnAbleDbContext(options))
        {
            var job = await db.Set<ExamPaperScenarioAudioGeneration>().SingleAsync();
            job.Revision = Guid.NewGuid(); job.Status = "Pending";
            await db.SaveChangesAsync();
        }
        Assert.False(await first.CompleteAsync(paperId, claim.Revision, null, "OLD_RESULT", DateTimeOffset.UtcNow, default));
    }

    [Theory]
    [InlineData(true, 1, "Failed", 1)]
    [InlineData(true, 2, "Pending", 1)]
    [InlineData(false, 2, "Pending", 0)]
    public async Task ScenarioWorkerPreservesRetryAndDisabledBehaviorWithScopedServices(bool enabled, int maxAttempts,
        string expectedStatus, int expectedAttempts)
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        Guid paperId;
        await using (var db = new LearnAbleDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var exam = new ExamSubject
            {
                SubjectId = await db.Subjects.Select(x => x.SubjectId).FirstAsync(),
                ExamTypeId = await db.ExamTypes.Select(x => x.ExamTypeId).FirstAsync(),
                SemesterId = await db.Semesters.Select(x => x.SemesterId).FirstAsync(),
                CreatedBy = await db.AppUsers.Where(x => x.Role == LearnAble.BE.Repositories.Enums.UserRole.Lecturer)
                    .Select(x => x.UserId).FirstAsync()
            };
            var paper = new ExamPaper { ExamSubject = exam, Scenario = "Scenario retry test." };
            paperId = paper.ExamPaperId;
            db.Add(paper);
            db.Add(new ExamPaperScenarioAudioGeneration { ExamPaperId = paperId, SourceHash = AudioGenerationText.Hash(paper.Scenario) });
            await db.SaveChangesAsync();
        }
        var tts = new Mock<ITtsClient>();
        tts.Setup(x => x.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Simulated TTS failure"));
        var storage = new FakeAudioStorage();
        await using var provider = WorkerServices(options);
        using var worker = new ScenarioAudioWorker(provider.GetRequiredService<IServiceScopeFactory>(), tts.Object, storage,
            Options.Create(new S3AudioSettings { BucketName = "test", KeyPrefix = "audio" }),
            Options.Create(new TtsSettings { Enabled = enabled, MaxAttempts = maxAttempts }), TimeProvider.System,
            NullLogger<ScenarioAudioWorker>.Instance);
        Assert.Equal(enabled, await worker.RunOnceAsync(default));
        Assert.False(await worker.RunOnceAsync(default));
        await using var verify = new LearnAbleDbContext(options);
        var job = await verify.Set<ExamPaperScenarioAudioGeneration>().SingleAsync(x => x.ExamPaperId == paperId);
        Assert.Equal(expectedStatus, job.Status);
        Assert.Equal(expectedAttempts, job.Attempts);
        Assert.Null(job.LockedUntil);
        Assert.Equal(enabled ? "TTS_OR_STORAGE_FAILED" : null, job.ErrorCode);
        if (enabled) { Assert.True(job.NextAttemptAt > DateTimeOffset.UtcNow); }
        Assert.Empty(storage.Objects);
        tts.Verify(x => x.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            enabled ? Times.Once() : Times.Never());
    }

    private static ServiceProvider WorkerServices(DbContextOptions<LearnAbleDbContext> options)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_HOST"] = "127.0.0.1", ["DB_PORT"] = "1", ["DB_NAME"] = "scenario_scope_tests",
            ["DB_USER"] = "test_only", ["DB_PASSWORD"] = "unused", ["DB_SSL_MODE"] = "Disable"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLearnAbleRepositories(configuration);
        services.RemoveAll<DbContextOptions<LearnAbleDbContext>>();
        // Preserve the scoped application provider used by AddDbContext in production.
        // Standalone options would hide the disposed-provider regression.
        services.AddScoped(provider => new DbContextOptionsBuilder<LearnAbleDbContext>(options)
            .UseApplicationServiceProvider(provider).Options);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    [Fact]
    public async Task SnapshotPlaybackUsesFrozenTextAndAudio()
    {
        var source = new ExamScenarioSnapshot("Original scenario", "Instructions", true,
            new ExamAudio("bucket", "frozen.wav", "scenario.wav", "audio/wav", 3, null));
        var json = JsonSerializer.Serialize(source, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var view = await ExamScenarioPlayback.ReadAsync(json, audio => Task.FromResult<AttemptPlaybackDto?>(new(audio.ObjectKey, DateTimeOffset.UtcNow)));
        Assert.Equal("Original scenario", view!.Content);
        Assert.Equal("frozen.wav", view.Audio!.Url);
        Assert.True(view.PreserveQuestionOrder);
        Assert.Null(await ExamScenarioPlayback.ReadAsync(null, _ => throw new InvalidOperationException()));
    }

    [Fact]
    public async Task ScenarioServiceRequiresReadyAudioAndEnforcesOwnership()
    {
        var paper = new ExamPaper { Scenario = "Story", ExamSubject = new ExamSubject { CreatedBy = Guid.NewGuid(), Subject = new Subject { UniversityId = Guid.NewGuid() } } };
        var repo = new Mock<IExamPaperScenarioRepository>();
        repo.Setup(x => x.PaperAsync(paper.ExamPaperId, default)).ReturnsAsync(paper);
        var access = new Mock<IUniversityAccessContext>();
        access.SetupGet(x => x.Role).Returns("Lecturer");
        access.SetupGet(x => x.UserId).Returns(paper.ExamSubject.CreatedBy);
        access.SetupGet(x => x.UniversityId).Returns(paper.ExamSubject.Subject.UniversityId);
        var service = new ExamPaperScenarioService(repo.Object, access.Object, new FakeAudioStorage(), TimeProvider.System);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.FreezeAsync(paper, default));
        access.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        var denied = await Assert.ThrowsAsync<ExamAuthoringException>(() => service.GetAudioAsync(paper.ExamPaperId, false, default));
        Assert.Equal(ExamError.NotFound, denied.Error);
    }
}
