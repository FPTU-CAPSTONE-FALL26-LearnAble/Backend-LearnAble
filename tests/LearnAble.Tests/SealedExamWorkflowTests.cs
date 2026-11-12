using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class SealedExamWorkflowTests
{
    private sealed record Access(Guid? UniversityId, Guid? UserId, string? Role) : IUniversityAccessContext
    {
        public bool IsSystemAdministrator => false;
    }

    private sealed class Keys : IExamKeyProtector
    {
        private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
        public Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken ct) => Task.FromResult((_key.ToArray(), new byte[] { 1 }, "test"));
        public Task<byte[]> UnwrapAsync(
        string keyId,
        byte[] wrapped,
        string context,
        CancellationToken ct
    ) => Task.FromResult(_key.ToArray());
    }

    private sealed class Objects : IExamPackageStorage
    {
        public readonly Dictionary<StoredExamObject, byte[]> Data = new();
        public readonly Dictionary<string, byte[]> Sources = new();
        public bool FailCopy { get; set; }

        public Task<StoredExamObject> PutAsync(
        string bucket,
        string key,
        byte[] content,
        CancellationToken ct
    )
        {
            var item = new StoredExamObject(bucket, key, Guid.NewGuid().ToString());
            Data.Add(item, content.ToArray());
            return Task.FromResult(item);
        }

        public Task<byte[]> GetAsync(StoredExamObject item, CancellationToken ct) => Task.FromResult(Data[item].ToArray());
        public Task<bool> ExistsAsync(StoredExamObject item, CancellationToken ct) => Task.FromResult(Data.ContainsKey(item));
        public Task<StoredExamObject> CopyAsync(
        string sourceBucket,
        string sourceKey,
        string bucket,
        string key,
        CancellationToken ct,
        string? sourceVersionId = null
    )
        {
            if (FailCopy)
            {
                throw new IOException("simulated storage outage");
            }

            return PutAsync(bucket, key, sourceVersionId is null ? Sources[sourceKey] : Data[new(sourceBucket, sourceKey, sourceVersionId)], ct);
        }

        public Task DeleteAsync(StoredExamObject item, CancellationToken ct)
        {
            Data.Remove(item);
            return Task.CompletedTask;
        }

        public Task<string> GetReadUrlAsync(StoredExamObject item, DateTimeOffset expires, CancellationToken ct) => Task.FromResult("https://test.invalid/audio?versionId=" + item.VersionId);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public readonly LearnAbleDbContext Db = new(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public readonly Objects Storage = new();
        public readonly Keys Keys = new();
        public readonly Guid Actor = Guid.NewGuid();
        public readonly Guid University = Guid.NewGuid();
        public ExamPaper Paper = null !;
        public async Task Initialize()
        {
            var subject = new Subject
            {
                UniversityId = University
            };
            var semester = new Semester
            {
                UniversityId = University,
                StartDate = new(2020, 1, 1),
                EndDate = new(2040, 1, 1)
            };
            var exam = new ExamSubject
            {
                Subject = subject,
                Semester = semester,
                CreatedBy = Actor,
                RequiresSealing = true
            };
            Paper = new ExamPaper
            {
                ExamSubject = exam,
                Name = "Private paper",
                PaperCode = "A"
            };
            var audio = new ExamAudio("source", "source.mp3", "source.mp3", "audio/mpeg", 3, Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })));
            var frozen = new FrozenQuestion(1, DateTimeOffset.UtcNow, Guid.NewGuid(), "secret content", LearnAble.BE.Services.Enums.QuestionType.Essay, LearnAble.BE.Services.Enums.QuestionDifficulty.Easy, "secret answer", "rubric", 100, audio, [], exam.ExamTypeId);
            var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            json.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
            Paper.Questions.Add(new ExamQuestion { QuestionId = frozen.QuestionId, DisplayOrder = 1, MaxScore = 5, QuestionSnapshot = JsonSerializer.Serialize(frozen, json) });
            Db.Add(Paper);
            await Db.SaveChangesAsync();
            Storage.Sources["source.mp3"] = [1, 2, 3];
        }

        public SealedExamPaperService Service(Guid? actor = null, string role = "Lecturer") => new(
            new ExamPaperVersionRepository(Db),
            new ExamAuthoringRepository(Db),
            Storage,
            new ExamPackageCipher(Keys),
            new Access(University, actor ?? Actor, role),
            Options.Create(new LearnAble.BE.Services.Settings.SealedExamSettings { Bucket = "sealed" }),
            NullLogger<SealedExamPaperService>.Instance
        );
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task SealingPinsAudioHidesPlaintextAndRetriesWithoutCreatingAnotherVersion()
    {
        await using var f = new Fixture();
        await f.Initialize();
        var service = f.Service();
        var metadata = await service.SealAsync(f.Paper.ExamPaperId, f.Paper.RowVersion, default);
        var snapshot = Assert.Single(f.Paper.Questions).QuestionSnapshot;
        Assert.DoesNotContain("secret", snapshot);
        Assert.Contains("sealedVersion", snapshot);
        Assert.DoesNotContain(await f.Db.AuditLogs.ToListAsync(), a => a.Changes.Contains("secret", StringComparison.Ordinal));
        Assert.Equal(metadata.VersionId, (await service.SealAsync(f.Paper.ExamPaperId, 0, default)).VersionId);
        Assert.Single(await f.Db.Set<ExamPaperVersion>().ToListAsync());
        f.Storage.Sources.Clear();
        var frozen = await service.PreviewAsync(f.Paper.ExamPaperId, metadata.VersionId, default);
        var audio = Assert.Single(frozen.Questions).Snapshot.Audio;
        Assert.NotNull(audio.StorageVersionId);
        Assert.Equal("secret content", frozen.Questions[0].Snapshot.Content);
        Assert.Equal(new byte[] { 1, 2, 3 }, await f.Storage.GetAsync(new(audio.Bucket, audio.ObjectKey, audio.StorageVersionId!), default));
        await Assert.ThrowsAsync<ExamAuthoringException>(() => f.Service(Guid.NewGuid()).PreviewAsync(f.Paper.ExamPaperId, metadata.VersionId, default));
        var next = await service.CreateDraftAsync(f.Paper.ExamPaperId, metadata.VersionId, default);
        Assert.Equal(2, next.Version);
        Assert.Equal("secret content", Assert.Single(next.Questions).Snapshot.Content);
        Assert.NotEqual(audio.ObjectKey, next.Questions[0].Snapshot.Audio.ObjectKey);
        var nextVersion = await service.SealAsync(next.ExamPaperId, next.Revision, default);
        Assert.NotEqual(metadata.VersionId, nextVersion.VersionId);
        var version = await f.Db.Set<ExamPaperVersion>().SingleAsync(v => v.PaperVersionId == metadata.VersionId);
        var ciphertext = f.Storage.Data[new(version.StorageBucket, version.EncryptedObjectKey, version.StorageVersionId)];
        ciphertext[^1] ^= 1;
        await Assert.ThrowsAsync<ExamAuthoringException>(() => f.Service().ReadAsync(metadata.VersionId, default));
    }

    [Fact]
    public async Task SealingAndNewDraftKeepWaveAudioWithoutConversion()
    {
        await using var fixture = new Fixture();
        await fixture.Initialize();
        var question = Assert.Single(fixture.Paper.Questions);
        var snapshot = System.Text.Json.Nodes.JsonNode.Parse(question.QuestionSnapshot)!;
        snapshot["audio"]!["contentType"] = "audio/wav";
        snapshot["audio"]!["originalFileName"] = "question.wav";
        question.QuestionSnapshot = snapshot.ToJsonString();
        await fixture.Db.SaveChangesAsync();
        var service = fixture.Service();
        var version = await service.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default);
        var content = await service.PreviewAsync(fixture.Paper.ExamPaperId, version.VersionId, default);
        var audio = Assert.Single(content.Questions).Snapshot.Audio;
        Assert.Equal("audio/wav", audio.ContentType);
        Assert.EndsWith(".wav", audio.ObjectKey);
        var copiedBytes = await fixture.Storage.GetAsync(new(audio.Bucket, audio.ObjectKey, audio.StorageVersionId!), default);
        Assert.Equal(fixture.Storage.Sources["source.mp3"], copiedBytes);
        var draft = await service.CreateDraftAsync(fixture.Paper.ExamPaperId, version.VersionId, default);
        Assert.Equal("audio/wav", Assert.Single(draft.Questions).Snapshot.Audio.ContentType);
        Assert.EndsWith(".wav", draft.Questions[0].Snapshot.Audio.ObjectKey);
    }

    [Fact]
    public async Task FailedSealingDoesNotPublishVersion()
    {
        await using var f = new Fixture();
        await f.Initialize();
        f.Storage.FailCopy = true;
        await Assert.ThrowsAsync<IOException>(() => f.Service().SealAsync(f.Paper.ExamPaperId, 0, default));
        Assert.Empty(await f.Db.Set<ExamPaperVersion>().ToListAsync());
        Assert.Equal(ExamPaperStatus.Draft, f.Paper.Status);
    }

}
