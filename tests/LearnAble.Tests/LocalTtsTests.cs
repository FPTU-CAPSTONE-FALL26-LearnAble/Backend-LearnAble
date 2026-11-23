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
        public LearnAbleDbContext Db { get; } = new(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public Access Access { get; } = new();
        public Clock Clock { get; } = new();
        public Storage Storage { get; } = new();
        public MaterialSlide Page { get; private set; } = null!;
        public LocalTtsService Service => new(new LocalTtsRepository(Db), Storage, Access, Options.Create(new LocalTtsSettings()), Options.Create(new S3MaterialSettings()), Clock);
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
                Material = new LearningMaterial { TopicId = topic.TopicId, UploadedBy = lecturer.UserId, UniversityId = lecturer.UniversityId, FileSha256 = "source", Status = MaterialStatus.Published }
            };
            Db.Add(Page);
            await Db.SaveChangesAsync();
        }
        public Task<TtsJobDto> Queue(Guid? key = null, string? text = null) => Service.GenerateAsync(Page.Id, new(text, "learnable_vi", 1, key ?? Guid.NewGuid()), default);
        public Task<TtsPairDto> Pair() => Service.RegisterAsync("Test GPU", "0.1.0", "ngoc-huyen-kaggle-20261108", "{}", default);
        public ValueTask DisposeAsync() => Db.DisposeAsync();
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
