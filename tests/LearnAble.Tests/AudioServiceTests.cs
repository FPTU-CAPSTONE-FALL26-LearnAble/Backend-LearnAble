using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System.Linq.Expressions;
using LearnAble.BE.Repositories.Exceptions;
using Xunit;

namespace LearnAble.BE.Tests;

public class AudioServiceTests
{
    private static QuestionAudioService Service(LearnAbleDbContext db, IAudioObjectStorage storage, IGenericRepository<QuestionAudio>? audio = null) =>
        new(new QuestionRepository(db), new QuestionOptionRepository(db),
            audio ?? new GenericRepository<QuestionAudio>(db), new GenericRepository<QuestionOptionAudio>(db), storage,
            Options.Create(new S3AudioSettings()), NullLogger<QuestionAudioService>.Instance);

    [Fact]
    public async Task Metadata_Failure_Compensates_By_Deleting_New_S3_Object()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new LearnAbleDbContext(options); await db.Database.EnsureCreatedAsync();
        var parent = await db.Questions.FirstAsync();
        var audio = new Mock<IGenericRepository<QuestionAudio>>();
        audio.Setup(r => r.FindSingleAsync(It.IsAny<Expression<Func<QuestionAudio, bool>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<QuestionAudio, bool>> predicate, CancellationToken ct) => db.QuestionAudios.SingleOrDefaultAsync(predicate, ct));
        audio.Setup(r => r.AddAsync(It.IsAny<QuestionAudio>())).Returns((QuestionAudio entity) => { db.Add(entity); return Task.CompletedTask; });
        audio.Setup(r => r.SaveChangesAsync()).ThrowsAsync(new RepositoryException(PersistenceFailure.Concurrency));
        var storage = new FakeAudioStorage();
        await Assert.ThrowsAsync<AudioConflictException>(() => Service(db, storage, audio.Object)
            .UploadQuestionAsync(parent.QuestionId, "audio.mp3", new MemoryStream(AudioApiTests.Mp3()), default));
        Assert.Equal(1, storage.Uploads); Assert.Equal(1, storage.Deletes); Assert.Empty(storage.Objects);
        Assert.False(await db.QuestionAudios.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task Concurrent_Replacement_Does_Not_Overwrite_Winner_And_Deletes_Losing_Upload()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new LearnAbleDbContext(options); await db.Database.EnsureCreatedAsync();
        var parent = await db.Questions.FirstAsync();
        var storage = new Mock<IAudioObjectStorage>(); var keys = new List<string>();
        storage.Setup(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns(async (string bucket, string key, Stream data, CancellationToken ct) =>
            {
                keys.Add(key);
                if (keys.Count == 2)
                {
                    await using var competing = new LearnAbleDbContext(options);
                    var record = await competing.QuestionAudios.SingleAsync(a => a.QuestionId == parent.QuestionId);
                    record.ObjectKey = "audio/winner.mp3"; record.Revision = Guid.NewGuid(); await competing.SaveChangesAsync();
                }
            });
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var service = Service(db, storage.Object);
        await service.UploadQuestionAsync(parent.QuestionId, "first.mp3", new MemoryStream(AudioApiTests.Mp3()), default);
        await Assert.ThrowsAsync<AudioConflictException>(() => service.UploadQuestionAsync(parent.QuestionId, "second.mp3", new MemoryStream(AudioApiTests.Mp3()), default));
        await using var verify = new LearnAbleDbContext(options);
        Assert.Equal("audio/winner.mp3", (await verify.QuestionAudios.SingleAsync()).ObjectKey);
        storage.Verify(s => s.DeleteAsync("learnanble", keys[1], It.IsAny<CancellationToken>()), Times.Once);
        storage.Verify(s => s.DeleteAsync(It.IsAny<string>(), "audio/winner.mp3", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Id3_Tag_Without_Audio_And_Truncated_Frame_Are_Rejected()
    {
        byte[] tagOnly = [0x49, 0x44, 0x33, 4, 0, 0, 0, 0, 0, 0];
        await Assert.ThrowsAsync<InvalidRequestException>(() => Mp3Upload.ReadAsync("audio.mp3", new MemoryStream(tagOnly), default));
        await Assert.ThrowsAsync<InvalidRequestException>(() => Mp3Upload.ReadAsync("audio.mp3", new MemoryStream([0xff, 0xfb, 0x90, 0x64]), default));
        using var valid = await Mp3Upload.ReadAsync("audio.MP3", new MemoryStream(tagOnly.Concat(AudioApiTests.Mp3()).ToArray()), default);
        Assert.True(valid.Length > 417);
    }

    [Fact]
    public async Task Delete_Metadata_Failure_Is_Reported_And_Retry_Can_Remove_Already_Missing_Object()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var storage = new FakeAudioStorage(); Guid questionId;
        await using (var db = new LearnAbleDbContext(options))
        {
            await db.Database.EnsureCreatedAsync(); questionId = (await db.Questions.FirstAsync()).QuestionId;
            await Service(db, storage).UploadQuestionAsync(questionId, "voice.mp3", new MemoryStream(AudioApiTests.Mp3()), default);
            var audio = new Mock<IGenericRepository<QuestionAudio>>();
            audio.Setup(r => r.FindSingleAsync(It.IsAny<Expression<Func<QuestionAudio, bool>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<QuestionAudio, bool>> predicate, CancellationToken ct) => db.QuestionAudios.SingleOrDefaultAsync(predicate, ct));
            audio.Setup(r => r.Remove(It.IsAny<QuestionAudio>())).Callback((QuestionAudio entity) => db.Remove(entity));
            audio.Setup(r => r.SaveChangesAsync()).ThrowsAsync(new RepositoryException(PersistenceFailure.Concurrency));
            await Assert.ThrowsAsync<AudioConflictException>(() => Service(db, storage, audio.Object).RemoveQuestionAudioAsync(questionId));
            Assert.Empty(storage.Objects);
        }
        await using var retry = new LearnAbleDbContext(options);
        Assert.True(await retry.QuestionAudios.AnyAsync(a => a.QuestionId == questionId));
        await Service(retry, storage).RemoveQuestionAudioAsync(questionId);
        Assert.False(await retry.QuestionAudios.AnyAsync(a => a.QuestionId == questionId));
        Assert.Equal(2, storage.Deletes);
    }

    [Fact]
    public async Task Concurrent_Delete_Does_Not_Remove_New_Replacement_Metadata()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new LearnAbleDbContext(options); await db.Database.EnsureCreatedAsync();
        var question = await db.Questions.FirstAsync();
        var storage = new Mock<IAudioObjectStorage>();
        storage.Setup(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var service = Service(db, storage.Object);
        await service.UploadQuestionAsync(question.QuestionId, "voice.mp3", new MemoryStream(AudioApiTests.Mp3()), default);
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string bucket, string key, CancellationToken ct) =>
            {
                await using var competing = new LearnAbleDbContext(options);
                var audio = await competing.QuestionAudios.SingleAsync();
                audio.ObjectKey = "audio/new-replacement.mp3"; audio.Revision = Guid.NewGuid();
                await competing.SaveChangesAsync();
            });
        await Assert.ThrowsAsync<AudioConflictException>(() => service.RemoveQuestionAudioAsync(question.QuestionId));
        await using var verify = new LearnAbleDbContext(options);
        Assert.Equal("audio/new-replacement.mp3", (await verify.QuestionAudios.SingleAsync()).ObjectKey);
        storage.Verify(s => s.DeleteAsync(It.IsAny<string>(), "audio/new-replacement.mp3", It.IsAny<CancellationToken>()), Times.Never);
    }
}
