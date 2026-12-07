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
using Microsoft.EntityFrameworkCore;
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
