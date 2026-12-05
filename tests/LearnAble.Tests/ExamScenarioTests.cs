using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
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
        var worker = new ScenarioAudioWorker(() => new(options), tts, storage,
            Options.Create(new S3AudioSettings { BucketName = "test", KeyPrefix = "audio" }),
            Options.Create(new TtsSettings { Enabled = true }), TimeProvider.System, NullLogger<ScenarioAudioWorker>.Instance);
        Assert.True(await worker.RunOnceAsync(default));
        Assert.Single(tts.Texts);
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
