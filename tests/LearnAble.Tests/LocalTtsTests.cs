using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LocalTtsTests
{
    private sealed class Access : IUniversityAccessContext
    {
        public Guid? UserId { get; set; }
        public Guid? UniversityId { get; set; }
        public string? Role { get; set; } = "Lecturer";
        public long? SecurityVersion { get; set; } = 0;
        public bool IsSystemAdministrator => false;
    }
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    internal sealed class Storage : ILocalTtsStorage
    {
        public byte[] Bytes { get; set; } = Wave();
        public bool FailSeal { get; set; }
        public Dictionary<string, byte[]> Final { get; } = new();
        public Task<string> GetUploadUrlAsync(string bucket, string key, DateTimeOffset expiry, CancellationToken ct) => Task.FromResult("https://s3.invalid/staging");
        public Task<byte[]> ReadWaveAsync(string bucket, string key, CancellationToken ct) => Task.FromResult(Bytes);
        public Task SealAsync(string bucket, string key, byte[] bytes, CancellationToken ct)
        {
            if (FailSeal) { throw new LearnAble.BE.Repositories.Exceptions.FileStorageException(); }
            Final[key] = bytes.ToArray();
            return Task.CompletedTask;
        }
        public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiry, CancellationToken ct) => Task.FromResult("https://s3.invalid/" + key);
        public Task DeleteAsync(string bucket, string key, CancellationToken ct) { Final.Remove(key); return Task.CompletedTask; }
    }
    internal static byte[] Wave()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8); writer.Write(16036); writer.Write("WAVEfmt "u8); writer.Write(16);
        writer.Write((short)1); writer.Write((short)1); writer.Write(8000); writer.Write(16000); writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(16000); writer.Write(new byte[16000]);
        return stream.ToArray();
    }
    private sealed class Scenario : IAsyncDisposable
    {
        public DbContextOptions<LearnAbleDbContext> DbOptions { get; } = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        public LearnAbleDbContext Db { get; }
        public Scenario() { Db = new(DbOptions); }
        public Access Access { get; } = new();
        public Clock Clock { get; } = new();
        public Storage Storage { get; } = new();
        public MaterialSlide Page { get; private set; } = null!;
        public LocalTtsSettings Settings { get; } = new();
        public LocalTtsService Service => new(new LocalTtsRepository(Db), Storage, Access, Options.Create(Settings), Options.Create(new S3MaterialSettings()), Clock);
        public async Task Init()
        {
            await Db.Database.EnsureCreatedAsync();
            var lecturer = await Db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
            Access.UserId = lecturer.UserId;
            Access.UniversityId = lecturer.UniversityId;
            Access.SecurityVersion = lecturer.SecurityVersion;
            var topic = await Db.Topics.FirstAsync(t => t.Subject.UniversityId == lecturer.UniversityId);
            Page = new MaterialSlide
            {
                PageNumber = 1,
                SourceHash = "source",
                OriginalText = "Original",
                TtsText = "Narration",
                Material = new LearningMaterial { TopicId = topic.TopicId, UploadedBy = lecturer.UserId, UniversityId = lecturer.UniversityId!.Value, FileSha256 = "source", Status = MaterialStatus.Published }
            };
            Db.Add(Page);
            await Db.SaveChangesAsync();
        }
        public Task<TtsJobDto> Queue(Guid? key = null, string? text = null) => Service.GenerateAsync(Page.Id, new(text, "learnable_vi", 1, key ?? Guid.NewGuid()), default);
        public Task<TtsPairDto> Pair() => Service.RegisterAsync("Test GPU", "0.1.0", "ngoc-huyen-kaggle-20261108", "{}", default);
        public async Task<Question> Question()
        {
            var question = new Question { TopicId = Page.Material.TopicId, CreatedBy = Access.UserId!.Value, Content = "Question narration" };
            question.Options.Add(new QuestionOption { Content = "Answer one", DisplayOrder = 1 });
            question.Options.Add(new QuestionOption { Content = "Answer two", DisplayOrder = 2 });
            Db.Add(question);
            await Db.SaveChangesAsync();
            return question;
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task EnglishRequiresConfiguredVoiceAndOptionsPreserveVietnameseDefault()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        Assert.Equal("vi", Assert.Single(s.Service.Options().QuestionVoices!).Language);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), Language: "en"), default));
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), Language: "fr"), default));
        Assert.Empty(s.Db.QuestionAudioGenerations);
        Assert.False(new LocalTtsSettings { QuestionVoices = new() { new() { Language = "en" } } }.HasValidQuestionVoices());
        s.Settings.QuestionVoices.Add(EnglishVoice());
        Assert.Equal(2, s.Service.Options().QuestionVoices!.Count);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), Language: "en", VoiceId: "missing"), default));
        var jobs = await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), Language: "en"), default);
        Assert.Equal(3, jobs.Count);
        Assert.All(await s.Db.QuestionAudioGenerations.ToListAsync(), job =>
        {
            Assert.Equal("en", job.LocalLanguage);
            Assert.Equal("test-en", job.Voice);
            Assert.Equal("test-english-model", job.LocalModelId);
        });
    }

    private static LocalTtsVoiceSettings EnglishVoice() => new()
    { Language = "en", VoiceId = "test-en", ModelId = "test-english-model", ModelVersion = "test-en-v1" };

    [Fact]
    public async Task EnglishJobsKeepSelectedModelAcrossConfigurationChangesAndTextResets()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        var english = EnglishVoice();
        s.Settings.QuestionVoices.Add(english);
        Assert.True(s.Settings.HasValidQuestionVoices());
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false, Language: "en"), default);
        var vietnameseAgent = await s.Pair();
        Assert.Null(await s.Service.ClaimAsync(vietnameseAgent.AgentId, default));
        var englishAgent = await s.Service.RegisterAsync("English GPU", "1", "test-en-v1", "{}", default);
        english.ModelId = "new-model"; english.ModelVersion = "new-version";
        var claim = (await s.Service.ClaimAsync(englishAgent.AgentId, default))!;
        Assert.Equal("en", claim.Language);
        Assert.Equal("test-en", claim.VoiceId);
        Assert.Equal("test-english-model", claim.ModelId);
        Assert.Equal("test-en-v1", claim.ModelVersion);
        question.Content = "Edited English narration";
        var scheduler = new QuestionAudioGenerationScheduler(new QuestionAudioGenerationRepository(s.Db), s.Clock);
        await scheduler.QueueIfChangedAsync(question.QuestionId, null, question.Content);
        await s.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.UploadAsync(englishAgent.AgentId, claim.JobId, claim.LeaseToken, default));
        var next = (await s.Service.ClaimAsync(englishAgent.AgentId, default))!;
        Assert.Equal("test-en-v1", next.ModelVersion);
        Assert.Equal("en", next.Language);
        await s.Service.UploadAsync(englishAgent.AgentId, next.JobId, next.LeaseToken, default);
        await s.Service.CompleteAsync(englishAgent.AgentId, next.JobId, next.LeaseToken, default);
        Assert.Equal(AudioGenerationStatus.Ready, (await s.Db.QuestionAudioGenerations.SingleAsync()).Status);
    }

    [Fact]
    public async Task VoiceChangesRequireNewKeyAndForceAndMultiModelAgentsUseExactModelPairs()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        s.Settings.QuestionVoices.Add(EnglishVoice());
        var key = Guid.NewGuid();
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(key, false), default);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(key, false, true, "en"), default));
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false, Language: "en"), default));
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false, true, "en"), default);
        var agent = await s.Service.RegisterAsync("Multi GPU", "1", "test-en-v1", "{\"models\":[{\"modelId\":\"wrong-model\",\"modelVersion\":\"test-en-v1\"}]}", default);
        Assert.Null(await s.Service.ClaimAsync(agent.AgentId, default));
        await s.Service.DeviceHeartbeatAsync(agent.AgentId, s.Settings.ModelVersion,
            "{\"models\":[{\"modelId\":\"test-english-model\",\"modelVersion\":\"test-en-v1\"}]}", default);
        Assert.Equal("en", (await s.Service.ClaimAsync(agent.AgentId, default))!.Language);
    }

    [Fact]
    public async Task QuestionAndOptionsUseAgentQueueAndPublishToTheirOwnSegments()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        var request = new TtsQuestionGenerateDto(Guid.NewGuid());
        var jobs = await s.Service.GenerateQuestionAsync(question.QuestionId, request, default);
        Assert.Equal(3, jobs.Count);
        Assert.Equal(jobs.Select(j => j.JobId), (await s.Service.GenerateQuestionAsync(question.QuestionId, request, default)).Select(j => j.JobId));
        await using var worker = new AudioGenerationJobRepository(s.DbOptions);
        Assert.Empty(await worker.GetDueIdsAsync(s.Clock.Now, 10, default));
        var pair = await s.Pair();
        for (var i = 0; i < 3; i++)
        {
            var claim = (await s.Service.ClaimAsync(pair.AgentId, default))!;
            Assert.Equal(question.QuestionId, claim.QuestionId);
            Assert.Equal(claim.OptionId.HasValue ? "QuestionOption" : "Question", claim.JobType);
            Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
            await s.Service.RenewAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
            await s.Service.UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
            await s.Service.CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
            await s.Service.CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        }
        Assert.Single(await s.Db.QuestionAudios.Where(a => a.QuestionId == question.QuestionId).ToListAsync());
        Assert.Equal(2, await s.Db.QuestionOptionAudios.CountAsync(a => a.QuestionOption.QuestionId == question.QuestionId));
        Assert.Equal(3, s.Storage.Final.Count);
        Assert.All(await s.Db.QuestionAudioGenerations.Where(g => g.QuestionId == question.QuestionId).ToListAsync(), g => Assert.Equal(AudioGenerationStatus.Ready, g.Status));
    }

    [Fact]
    public async Task QuestionLeasesRejectForeignOwnersTextEditsAndExpiredAttempts()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        var owner = s.Access.UserId;
        s.Access.UserId = Guid.NewGuid();
        Assert.Equal(LocalTtsError.NotFound, (await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid()), default))).Error);
        s.Access.UserId = owner;
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false), default);
        var pair = await s.Pair();
        var first = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        question.Content = "Edited narration";
        await s.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.UploadAsync(pair.AgentId, first.JobId, first.LeaseToken, default));
        s.Clock.Now = first.LeaseExpiresAt;
        var second = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        Assert.Equal("Edited narration", second.TextSnapshot);
        Assert.NotEqual(first.LeaseToken, second.LeaseToken);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.CompleteAsync(pair.AgentId, first.JobId, first.LeaseToken, default));
        await s.Service.FailAsync(pair.AgentId, second.JobId, second.LeaseToken, true, default);
        var third = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        await s.Service.FailAsync(pair.AgentId, third.JobId, third.LeaseToken, true, default);
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
        Assert.Equal(AudioGenerationStatus.Failed, (await s.Db.QuestionAudioGenerations.SingleAsync()).Status);
    }

    [Fact]
    public async Task QuestionForceAndManualAudioInvalidateOldLeasesAndInvalidAudioCannotPublish()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        var pair = await s.Pair();
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false), default);
        var first = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false, true), default);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.UploadAsync(pair.AgentId, first.JobId, first.LeaseToken, default));
        var second = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        await s.Service.UploadAsync(pair.AgentId, second.JobId, second.LeaseToken, default);
        s.Storage.Bytes = new byte[100];
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.CompleteAsync(pair.AgentId, second.JobId, second.LeaseToken, default));
        Assert.Empty(s.Db.QuestionAudios);
        s.Storage.Bytes = Wave();
        var scheduler = new QuestionAudioGenerationScheduler(new QuestionAudioGenerationRepository(s.Db), s.Clock);
        await scheduler.MarkManualAudioAsync(question.QuestionId, null, "manual.wav");
        await s.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.CompleteAsync(pair.AgentId, second.JobId, second.LeaseToken, default));
        Assert.Empty(s.Storage.Final);
    }

    [Fact]
    public async Task QuestionGenerationPreservesExistingAudioAndValidatesAllSegmentsBeforeQueueing()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        s.Db.Add(new QuestionAudio { QuestionId = question.QuestionId, ObjectKey = "manual.wav" });
        await s.Db.SaveChangesAsync();
        var request = new TtsQuestionGenerateDto(Guid.NewGuid(), false);
        Assert.Equal("Ready", Assert.Single(await s.Service.GenerateQuestionAsync(question.QuestionId, request, default)).Status);
        var pair = await s.Pair();
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
        question.Options.First().Content = " ";
        await s.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), true, true), default));
        Assert.Single(s.Db.QuestionAudioGenerations);
        Assert.Equal("manual.wav", (await s.Db.QuestionAudios.SingleAsync()).ObjectKey);
        question.Status = QuestionStatus.Archived;
        await s.Db.SaveChangesAsync();
        Assert.Equal(LocalTtsError.Conflict, (await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateQuestionAsync(question.QuestionId, request, default))).Error);
    }

    [Fact]
    public async Task AgentCannotHoldMaterialAndQuestionLeasesTogether()
    {
        await using var s = new Scenario(); await s.Init();
        var question = await s.Question();
        await s.Service.GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false), default);
        await s.Queue();
        var pair = await s.Pair();
        var material = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        Assert.Equal("MaterialSlide", material.JobType);
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
        await s.Service.UploadAsync(pair.AgentId, material.JobId, material.LeaseToken, default);
        await s.Service.CompleteAsync(pair.AgentId, material.JobId, material.LeaseToken, default);
        var claim = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        Assert.Equal("Question", claim.JobType);
        await s.Queue();
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
    }

    [Fact]
    public async Task DuplicateRequestsUseImmutableSnapshotsAndNewRequestsCreateVersions()
    {
        await using var s = new Scenario(); await s.Init();
        var key = Guid.NewGuid(); var first = await s.Queue(key);
        Assert.Equal(first.JobId, (await s.Queue(key)).JobId);
        await s.Service.EditAsync(s.Page.Id, "Edited", default);
        Assert.Equal(LocalTtsError.Conflict, (await Assert.ThrowsAsync<LocalTtsException>(() => s.Queue(key))).Error);
        Assert.Equal(2, (await s.Queue()).AudioVersion);
        Assert.Equal("Narration", (await s.Db.SlideAudios.FindAsync(first.AudioId))!.TextSnapshot);
        Assert.Equal("Original", s.Page.OriginalText);
    }

    [Fact]
    public async Task ForeignOwnershipEmptyNarrationAndUnsupportedSettingsCannotQueue()
    {
        await using var s = new Scenario(); await s.Init();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Queue(text: " "));
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateAsync(s.Page.Id, new(null, "other", 1, Guid.NewGuid()), default));
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateAsync(s.Page.Id, new(null, "learnable_vi", .95m, Guid.NewGuid()), default));
        s.Access.UserId = Guid.NewGuid();
        Assert.Equal(LocalTtsError.NotFound, (await Assert.ThrowsAsync<LocalTtsException>(() => s.Queue())).Error);
        Assert.Empty(s.Db.TtsGenerationJobs);
    }

    [Fact]
    public async Task DeviceClaimsAreScopedAndReclaimedLeasesInvalidateOldAgentWrites()
    {
        await using var s = new Scenario(); await s.Init(); await s.Queue();
        var owner = s.Access.UserId;
        s.Access.UserId = Guid.NewGuid(); var foreign = await s.Pair();
        Assert.Null(await s.Service.ClaimAsync(foreign.AgentId, default));
        s.Access.UserId = owner;
        var pair = await s.Pair(); var first = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
        s.Clock.Now = s.Clock.Now.AddMinutes(4);
        var second = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        Assert.NotEqual(first.LeaseToken, second.LeaseToken);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.UploadAsync(pair.AgentId, first.JobId, first.LeaseToken, default));
    }

    [Fact]
    public async Task RenewalReturnsServerExpiryAndCannotReviveCancelledOrExpiredLease()
    {
        await using var s = new Scenario(); await s.Init();
        var queued = await s.Queue(); var pair = await s.Pair();
        var claim = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        s.Clock.Now = s.Clock.Now.AddSeconds(30);
        var renewed = await s.Service.RenewAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        Assert.Equal(s.Clock.Now.AddSeconds(180), renewed.LeaseExpiresAt);
        Assert.True(renewed.LeaseExpiresAt > claim.LeaseExpiresAt);
        await s.Service.CancelAsync(queued.JobId, default);
        Assert.Equal(LocalTtsError.Conflict, (await Assert.ThrowsAsync<LocalTtsException>(() =>
            s.Service.RenewAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default))).Error);
        await s.Queue();
        var next = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        s.Clock.Now = next.LeaseExpiresAt;
        Assert.Equal(LocalTtsError.Conflict, (await Assert.ThrowsAsync<LocalTtsException>(() =>
            s.Service.RenewAsync(pair.AgentId, next.JobId, next.LeaseToken, default))).Error);
    }

    [Fact]
    public async Task PublishedAudioSurvivesFailedRegenerationAndCompletionIsIdempotent()
    {
        await using var s = new Scenario(); await s.Init();
        var queued = await s.Queue(); var pair = await s.Pair(); var claim = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        s.Access.Role = "Student";
        Assert.Equal("NotGenerated", (await s.Service.PublishedAsync(s.Page.Id, default)).Availability);
        s.Access.Role = "Lecturer";
        await s.Service.UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        await s.Service.CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        await s.Service.CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        Assert.Single(s.Storage.Final);
        Assert.Null(s.Page.PublishedAudioId);
        await s.Service.ApproveAsync(s.Page.Id, queued.AudioId, default);
        await s.Queue(text: "Regenerated");
        var next = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        await s.Service.FailAsync(pair.AgentId, next.JobId, next.LeaseToken, false, default);
        Assert.Equal(queued.AudioId, s.Page.PublishedAudioId);
        s.Access.Role = "Student";
        Assert.Equal("Published", (await s.Service.PublishedAsync(s.Page.Id, default)).Availability);
    }

    [Fact]
    public async Task InvalidWaveAndStorageFailureCannotCompleteOrPublish()
    {
        await using var s = new Scenario(); await s.Init(); var job = await s.Queue();
        var pair = await s.Pair(); var claim = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        await s.Service.UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        s.Storage.Bytes = new byte[100];
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.CompleteAsync(pair.AgentId, job.JobId, claim.LeaseToken, default));
        s.Storage.Bytes = Wave(); s.Storage.FailSeal = true;
        await Assert.ThrowsAsync<LearnAble.BE.Repositories.Exceptions.FileStorageException>(() => s.Service.CompleteAsync(pair.AgentId, job.JobId, claim.LeaseToken, default));
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.ApproveAsync(s.Page.Id, job.AudioId, default));
        Assert.Null(s.Page.PublishedAudioId);
    }

    [Fact]
    public async Task CancelRevocationAndAccountVersionChangeInvalidateCredentialsAndLeases()
    {
        await using var s = new Scenario(); await s.Init(); var job = await s.Queue(); var pair = await s.Pair();
        Assert.NotNull(await s.Service.AuthenticateAsync(pair.Token, default));
        var claim = (await s.Service.ClaimAsync(pair.AgentId, default))!;
        await s.Service.CancelAsync(job.JobId, default);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.UploadAsync(pair.AgentId, job.JobId, claim.LeaseToken, default));
        var lecturer = await s.Db.AppUsers.FindAsync(s.Access.UserId); lecturer!.SecurityVersion++;
        await s.Db.SaveChangesAsync();
        Assert.Null(await s.Service.AuthenticateAsync(pair.Token, default));
        await s.Service.RevokeAsync(pair.AgentId, default);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.ClaimAsync(pair.AgentId, default));
    }

    [Fact]
    public async Task RetriesExhaustAndSourceReplacementCancelsPendingJobs()
    {
        await using var s = new Scenario(); await s.Init(); await s.Queue(); var pair = await s.Pair();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.NotNull(await s.Service.ClaimAsync(pair.AgentId, default));
            s.Clock.Now = s.Clock.Now.AddMinutes(4);
        }
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
        Assert.Equal("FAILED", (await s.Db.TtsGenerationJobs.SingleAsync()).Status);
        var next = await s.Queue();
        s.Page.Material.FileSha256 = "replacement"; await s.Db.SaveChangesAsync();
        Assert.Null(await s.Service.ClaimAsync(pair.AgentId, default));
        Assert.Equal("CANCELLED", (await s.Db.TtsGenerationJobs.FindAsync(next.JobId))!.Status);
    }

    [Fact]
    public async Task BatchIsIdempotentAndForeignPageSelectionFails()
    {
        await using var s = new Scenario(); await s.Init(); var key = Guid.NewGuid();
        var first = await s.Service.GenerateAllAsync(s.Page.MaterialId, key, null, "learnable_vi", 1, default);
        var second = await s.Service.GenerateAllAsync(s.Page.MaterialId, key, null, "learnable_vi", 1, default);
        Assert.Equal(first.Jobs.Single().JobId, second.Jobs.Single().JobId);
        Assert.Equal(key, first.Jobs.Single().BatchId);
        Assert.Equal(first.Jobs.Single().JobId, (await s.Service.BatchAsync(key, default)).Jobs.Single().JobId);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateAllAsync(s.Page.MaterialId, key, new[] { Guid.NewGuid() }, "learnable_vi", 1, default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyBatchIsRejectedAndCanRetryAfterAddingNarration(bool explicitEmptySelection)
    {
        await using var s = new Scenario(); await s.Init();
        if (!explicitEmptySelection)
        {
            s.Page.TtsText = "   ";
            await s.Db.SaveChangesAsync();
        }
        var key = Guid.NewGuid();
        var error = await Assert.ThrowsAsync<LocalTtsException>(() => s.Service.GenerateAllAsync(s.Page.MaterialId,
            key, explicitEmptySelection ? Array.Empty<Guid>() : null, "learnable_vi", 1, default));
        Assert.Equal(LocalTtsError.InvalidRequest, error.Error);
        Assert.Contains("narration text", error.Message);
        Assert.Empty(s.Db.TtsGenerationJobs);
        Assert.Empty(s.Db.SlideAudios);

        s.Page.TtsText = "Narration ready for generation.";
        await s.Db.SaveChangesAsync();
        var batch = await s.Service.GenerateAllAsync(s.Page.MaterialId, key, null, "learnable_vi", 1, default);
        Assert.Single(batch.Jobs);
        Assert.Single((await s.Service.BatchAsync(key, default)).Jobs);
    }

    [Fact]
    public async Task PdfExtractionKeepsPageOrderAndFlagsEmptyPages()
    {
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        builder.AddPage(595, 842).AddText("First", 12, new UglyToad.PdfPig.Core.PdfPoint(30, 750), font);
        builder.AddPage(595, 842);
        builder.AddPage(595, 842).AddText("Third", 12, new UglyToad.PdfPig.Core.PdfPoint(30, 750), font);
        var document = await LearnAble.BE.Services.Materials.DocumentUpload.ReadAsync("pages.pdf", new MemoryStream(builder.Build()), default);
        Assert.Equal(new[] { "First", "", "Third" }, document.Pages);
    }

    [Fact]
    public void WaveValidationComputesDurationAndRejectsTruncation()
    {
        Assert.Equal(1, LocalTtsWave.Validate(Wave()));
        Assert.Throws<LocalTtsException>(() => LocalTtsWave.Validate(Wave()[..^1]));
    }
}
