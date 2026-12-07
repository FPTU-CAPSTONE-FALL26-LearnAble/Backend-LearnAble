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
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LocalScenarioTtsTests
{
    internal const string Capabilities = "{\"jobTypes\":[\"ExamPaperScenario\"]}";
    internal sealed class Access : IUniversityAccessContext
    {
        public Guid? UserId { get; set; }
        public Guid? UniversityId { get; set; }
        public string? Role => "Lecturer";
        public long? SecurityVersion => 0;
        public bool IsSystemAdministrator => false;
    }
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class Storage : ILocalTtsStorage
    {
        public FakeAudioStorage Objects { get; } = new();
        public byte[] Bytes { get; set; } = LocalTtsTests.Wave();
        public Func<Task>? BeforeSeal { get; set; }
        public Task<string> GetUploadUrlAsync(string bucket, string key, DateTimeOffset expiry, CancellationToken ct) => Task.FromResult("https://s3.invalid/" + key);
        public Task<byte[]> ReadWaveAsync(string bucket, string key, CancellationToken ct) => Task.FromResult(Bytes);
        public async Task SealAsync(string bucket, string key, byte[] bytes, CancellationToken ct)
        {
            if (BeforeSeal is not null) { await BeforeSeal(); }
            using var stream = new MemoryStream(bytes);
            await Objects.UploadAsync(bucket, key, stream, "audio/wav", ct);
        }
        public Task DeleteAsync(string bucket, string key, CancellationToken ct) => Objects.DeleteAsync(bucket, key, ct);
        public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct) => Objects.GetReadUrlAsync(bucket, key, expiresAt, ct);
    }
    private sealed class Scenario : IAsyncDisposable
    {
        public DbContextOptions<LearnAbleDbContext> Options { get; }
        public LearnAbleDbContext Db { get; }
        public Access Access { get; } = new();
        public Clock Clock { get; } = new();
        public Storage Storage { get; } = new();
        public LocalTtsSettings Settings { get; } = new();
        public ExamPaper Paper { get; private set; } = null!;
        public Scenario(DbContextOptions<LearnAbleDbContext>? options = null)
        {
            Options = options ?? new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            Db = new(Options);
        }
        public LocalTtsService Service(LearnAbleDbContext? db = null) => new(new LocalTtsRepository(db ?? Db), Storage, Access,
            Microsoft.Extensions.Options.Options.Create(Settings), Microsoft.Extensions.Options.Options.Create(new S3MaterialSettings()), Clock,
            Microsoft.Extensions.Options.Options.Create(new S3AudioSettings { BucketName = "scenario-test", KeyPrefix = "audio" }));
        public ExamPaperScenarioService Scenarios(LearnAbleDbContext? db = null) => new(new ExamPaperScenarioRepository(db ?? Db), Access,
            Storage.Objects, Clock, Microsoft.Extensions.Options.Options.Create(Settings), new LocalTtsRepository(db ?? Db));
        public async Task Init()
        {
            if (!Db.Database.IsRelational()) { await Db.Database.EnsureCreatedAsync(); }
            var university = await Db.Universities.FirstAsync();
            var lecturer = new AppUser
            {
                UniversityId = university.UniversityId,
                Role = UserRole.Lecturer,
                UserCode = Guid.NewGuid().ToString("N")[..20],
                Email = $"{Guid.NewGuid():N}@example.invalid",
                FullName = "Scenario Lecturer"
            };
            Access.UserId = lecturer.UserId; Access.UniversityId = university.UniversityId;
            Paper = new ExamPaper
            {
                PaperCode = Guid.NewGuid().ToString("N")[..20],
                Scenario = "A shared scenario.",
                Name = "Scenario test",
                ExamSubject = new ExamSubject
                {
                    SubjectId = await Db.Subjects.Where(s => s.UniversityId == university.UniversityId).Select(s => s.SubjectId).FirstAsync(),
                    ExamTypeId = await Db.ExamTypes.Where(t => t.UniversityId == university.UniversityId).Select(t => t.ExamTypeId).FirstAsync(),
                    SemesterId = await Db.Semesters.Select(s => s.SemesterId).FirstAsync(),
                    CreatedBy = lecturer.UserId
                }
            };
            Db.Add(lecturer); Db.Add(Paper);
            await Db.SaveChangesAsync();
            await Scenarios().QueueAsync(Paper, default);
            await Db.SaveChangesAsync();
        }
        public Task<TtsPairDto> Pair(string capabilities = Capabilities) => Service().RegisterAsync("Scenario GPU", "1.0", Settings.ModelVersion, capabilities, default);
        public async Task<TtsClaimDto> Claim(Guid agent) => Assert.IsType<TtsClaimDto>(await Service().ClaimAsync(agent, default));
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task ScenarioGoesFromPendingToReadyOnS3AndCanFreezeWithoutRegeneration()
    {
        await using var s = new Scenario(); await s.Init();
        Assert.Equal("AGENT_OFFLINE", (await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, false, default)).WaitingReason);
        var pair = await s.Pair();
        var claim = await s.Claim(pair.AgentId);
        Assert.Equal("ExamPaperScenario", claim.JobType);
        Assert.Equal(s.Paper.ExamPaperId, claim.PaperId);
        Assert.Equal(s.Paper.Scenario, claim.TextSnapshot);
        Assert.Equal(AudioGenerationText.Hash(s.Paper.Scenario!), claim.SourceHash);
        Assert.NotNull(claim.SourceRevision);
        Assert.Null(await s.Service().ClaimAsync(pair.AgentId, default));
        await s.Service().RenewAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        await s.Service().UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        await s.Service().CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        await s.Service().CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        var ready = await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, true, default);
        Assert.Equal("Ready", ready.Status); Assert.Equal("LocalAgent", ready.ProcessingMode); Assert.NotNull(ready.Audio);
        Assert.Equal(claim.JobId, ready.JobId);
        Assert.Single(s.Storage.Objects.Objects);
        var snapshot = await s.Scenarios().FreezeAsync(s.Paper, default);
        Assert.Equal(s.Paper.Scenario, snapshot.Content); Assert.NotNull(snapshot.Audio);
        Assert.Null(await s.Service().ClaimAsync(pair.AgentId, default));
    }

    [Fact]
    public async Task LegacyOrIncompatibleAgentDoesNotReceiveScenarioAndHeartbeatCanUpgradeCapability()
    {
        await using var s = new Scenario(); await s.Init();
        var pair = await s.Pair("{}");
        Assert.Null(await s.Service().ClaimAsync(pair.AgentId, default));
        Assert.Equal("AGENT_NOT_COMPATIBLE", (await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, false, default)).WaitingReason);
        await s.Service().DeviceHeartbeatAsync(pair.AgentId, s.Settings.ModelVersion,
            "{\"jobTypes\":[\"ExamPaperScenario\"],\"models\":[{\"modelId\":\"wrong\",\"modelVersion\":\"wrong\"}]}", default);
        Assert.Null(await s.Service().ClaimAsync(pair.AgentId, default));
        await s.Service().DeviceHeartbeatAsync(pair.AgentId, s.Settings.ModelVersion, Capabilities, default);
        Assert.Equal("AWAITING_AGENT_CLAIM", (await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, false, default)).WaitingReason);
        await s.Claim(pair.AgentId);
    }

    [Fact]
    public async Task RetryChoosesConfiguredEnglishVoiceAndDuplicateRequestDoesNotResetLease()
    {
        await using var s = new Scenario(); await s.Init();
        s.Settings.QuestionVoices.Add(new() { Language = "en", VoiceId = "english", ModelId = s.Settings.ModelId, ModelVersion = s.Settings.ModelVersion });
        var id = s.Paper.ExamPaperId;
        await s.Scenarios().GetAudioAsync(id, true, default, new("en", "english"));
        var pair = await s.Pair(); var claim = await s.Claim(pair.AgentId);
        Assert.Equal("en", claim.Language); Assert.Equal("english", claim.VoiceId);
        var revision = (await s.Db.Set<ExamPaperScenarioAudioGeneration>().SingleAsync()).Revision;
        await s.Scenarios().GetAudioAsync(id, true, default, new("en", "english"));
        Assert.Equal(revision, (await s.Db.Set<ExamPaperScenarioAudioGeneration>().SingleAsync()).Revision);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => s.Scenarios().GetAudioAsync(id, true, default, new("vi")));
        await Assert.ThrowsAsync<ExamAuthoringException>(() => s.Scenarios().GetAudioAsync(id, true, default, new("fr")));
    }

    [Fact]
    public async Task ExpiredLeaseIsReclaimedAndFailuresBackOffBeforeEventuallyFailing()
    {
        await using var s = new Scenario(); await s.Init();
        var first = await s.Pair(); var second = await s.Pair();
        var old = await s.Claim(first.AgentId);
        s.Clock.Now = old.LeaseExpiresAt.AddSeconds(1);
        var reclaimed = await s.Claim(second.AgentId);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().UploadAsync(first.AgentId, old.JobId, old.LeaseToken, default));
        await s.Service().FailAsync(second.AgentId, reclaimed.JobId, reclaimed.LeaseToken, true, default);
        Assert.Null(await s.Service().ClaimAsync(second.AgentId, default));
        Assert.Equal("RETRY_BACKOFF", (await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, false, default)).WaitingReason);
        s.Clock.Now = s.Clock.Now.AddMinutes(2);
        var last = await s.Claim(second.AgentId);
        await s.Service().FailAsync(second.AgentId, last.JobId, last.LeaseToken, true, default);
        Assert.Equal("Failed", (await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, false, default)).Status);
        await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, true, default);
        await s.Claim(second.AgentId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditOrPublishDuringUploadRejectsOldResultAndDeletesUncommittedObject(bool publish)
    {
        await using var s = new Scenario(); await s.Init();
        var pair = await s.Pair(); var claim = await s.Claim(pair.AgentId);
        await s.Service().UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        s.Storage.BeforeSeal = async () =>
        {
            await using var other = new LearnAbleDbContext(s.Options);
            var paper = await other.ExamPapers.SingleAsync(p => p.ExamPaperId == s.Paper.ExamPaperId);
            if (publish) { paper.Status = ExamPaperStatus.Published; }
            else { paper.Scenario = "Replacement scenario"; await s.Scenarios(other).QueueAsync(paper, default); }
            await other.SaveChangesAsync();
        };
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default));
        Assert.Empty(s.Storage.Objects.Objects);
        Assert.Empty(s.Db.Set<ExamPaperScenarioAudio>());
    }

    [Fact]
    public async Task OwnershipUniversityRevocationAndInvalidAudioAreEnforced()
    {
        await using var s = new Scenario(); await s.Init();
        var pair = await s.Pair(); var claim = await s.Claim(pair.AgentId);
        var other = await s.Pair();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().UploadAsync(other.AgentId, claim.JobId, claim.LeaseToken, default));
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().UploadAsync(pair.AgentId, claim.JobId, "wrong", default));
        var owner = s.Access.UserId;
        s.Access.UserId = Guid.NewGuid();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default));
        s.Access.UserId = owner;
        var university = s.Access.UniversityId; s.Access.UniversityId = Guid.NewGuid();
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default));
        s.Access.UniversityId = university;
        await s.Service().UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        s.Storage.Bytes = new byte[] { 1, 2, 3 };
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default));
        Assert.Empty(s.Db.Set<ExamPaperScenarioAudio>());
        await s.Service().RevokeAsync(pair.AgentId, default);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().RenewAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default));
    }

    [Fact]
    public async Task AgentWithScenarioLeaseCannotClaimQuestionAndAnotherAgentSeesBusyReason()
    {
        await using var s = new Scenario(); await s.Init();
        var pair = await s.Pair(); await s.Claim(pair.AgentId);
        var topic = await s.Db.Topics.FirstAsync(t => t.Subject.UniversityId == s.Access.UniversityId);
        var question = new Question { TopicId = topic.TopicId, CreatedBy = s.Access.UserId!.Value, Content = "Question" };
        s.Db.Add(question); await s.Db.SaveChangesAsync();
        await s.Service().GenerateQuestionAsync(question.QuestionId, new(Guid.NewGuid(), false), default);
        Assert.Null(await s.Service().ClaimAsync(pair.AgentId, default));
        s.Clock.Now = s.Clock.Now.AddSeconds(1);
        s.Paper.Scenario = "Changed scenario";
        await s.Scenarios().QueueAsync(s.Paper, default); await s.Db.SaveChangesAsync();
        var questionClaim = await s.Claim(pair.AgentId);
        Assert.Equal("Question", questionClaim.JobType);
        Assert.Equal("AGENT_BUSY", (await s.Scenarios().GetAudioAsync(s.Paper.ExamPaperId, false, default)).WaitingReason);
    }

    [Fact]
    public async Task SmokeScenarioCannotBeAttachedToPaper()
    {
        await using var s = new Scenario();
        s.Settings.AllowSmokeModel = true; s.Settings.ModelId = "smoke"; s.Settings.ModelVersion = "smoke-1";
        await s.Init();
        var pair = await s.Pair(); var claim = await s.Claim(pair.AgentId);
        await s.Service().UploadAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default);
        await Assert.ThrowsAsync<LocalTtsException>(() => s.Service().CompleteAsync(pair.AgentId, claim.JobId, claim.LeaseToken, default));
        Assert.Empty(s.Db.Set<ExamPaperScenarioAudio>());
    }

    [PostgresExamFact]
    public async Task ConcurrentAgentsClaimScenarioOnlyOnceOnPostgres()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!);
        Assert.Contains(connection.Host, new[] { "127.0.0.1", "localhost" });
        Assert.StartsWith("learnable_exam_check_", connection.Database);
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var s = new Scenario(options); await s.Init();
        var first = await s.Pair(); var second = await s.Pair();
        await using var db1 = new LearnAbleDbContext(options);
        await using var db2 = new LearnAbleDbContext(options);
        var claims = await Task.WhenAll(s.Service(db1).ClaimAsync(first.AgentId, default), s.Service(db2).ClaimAsync(second.AgentId, default));
        Assert.Single(claims, c => c is not null);
    }
}
