using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using ContractDifficulty = LearnAble.BE.Services.Enums.QuestionDifficulty;
using ContractType = LearnAble.BE.Services.Enums.QuestionType;
using ContractRole = LearnAble.BE.Services.Enums.UserRole;

namespace LearnAble.BE.Tests;

/// <summary>How question authoring feeds the TTS queue: create, edit, manual upload, delete and the approval gate.</summary>
public sealed class AudioGenerationQueueTests : IAsyncLifetime
{
    private readonly DbContextOptions<LearnAbleDbContext> _options =
        new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
    private LearnAbleDbContext _db = null!;
    private Topic _topic = null!;
    private AppUser _lecturer = null!;

    public async Task InitializeAsync()
    {
        _db = new LearnAbleDbContext(_options);
        await _db.Database.EnsureCreatedAsync();
        _topic = await _db.Topics.FirstAsync();
        _lecturer = await _db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private QuestionAudioGenerationScheduler Scheduler() => new(new QuestionAudioGenerationRepository(_db), TimeProvider.System);

    private QuestionService Questions() =>
        new(new QuestionRepository(_db), new GenericRepository<Topic>(_db), new QuestionAccess(), Scheduler());

    private QuestionOptionService OptionService(FakeAudioStorage? storage = null) =>
        new(new QuestionOptionRepository(_db), new QuestionRepository(_db), Audio(storage ?? new FakeAudioStorage()), new ExamAuthoringRepository(_db), Scheduler());

    private QuestionAudioService Audio(FakeAudioStorage storage) => new(
        new QuestionRepository(_db), new QuestionOptionRepository(_db), new GenericRepository<QuestionAudio>(_db), new GenericRepository<QuestionOptionAudio>(_db),
        storage, Options.Create(new S3AudioSettings()), NullLogger<QuestionAudioService>.Instance, Scheduler());

    private Task<QuestionDto> CreateAsync(string content = "Câu hỏi?") => Questions().CreateAsync(new CreateQuestionRequest(
        _topic.TopicId, content, ContractType.Single, ContractDifficulty.Easy, 1m, _lecturer.UserId, ContractRole.Lecturer,
        ExamTypeId: LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId));

    private async Task<QuestionAudioGeneration> SegmentAsync(Guid questionId, Guid? optionId = null)
    {
        await using var db = new LearnAbleDbContext(_options);
        return await db.QuestionAudioGenerations.SingleAsync(g => g.QuestionId == questionId && g.OptionId == optionId);
    }

    private async Task MarkReadyAsync(Guid questionId)
    {
        foreach (var generation in _db.QuestionAudioGenerations.Where(g => g.QuestionId == questionId))
        {
            generation.Status = AudioGenerationStatus.Ready;
        }

        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task NewQuestionAndOptionAreQueuedAsPending()
    {
        var question = await CreateAsync();
        var option = await OptionService().CreateAsync(new CreateQuestionOptionRequest(question.QuestionId, "Đáp án", true, 1));

        var questionSegment = await SegmentAsync(question.QuestionId);
        var optionSegment = await SegmentAsync(question.QuestionId, option.OptionId);
        Assert.Equal(AudioGenerationStatus.Pending, questionSegment.Status);
        Assert.Equal(AudioGenerationText.Hash("Câu hỏi?"), questionSegment.ContentSha256);
        Assert.Equal(AudioGenerationStatus.Pending, optionSegment.Status);
        Assert.Equal(AudioGenerationText.Hash("Đáp án"), optionSegment.ContentSha256);
    }

    [Fact]
    public async Task EditingQuestionTextResetsSegmentToPendingAndInvalidatesInFlightWork()
    {
        var question = await CreateAsync();
        await MarkReadyAsync(question.QuestionId);
        var before = await SegmentAsync(question.QuestionId);

        await Questions().UpdateAsync(question.QuestionId, new UpdateQuestionRequest("Câu hỏi đã sửa?", ContractType.Single, ContractDifficulty.Easy, 1m,
            ExamTypeId: LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId));

        var after = await SegmentAsync(question.QuestionId);
        Assert.Equal(AudioGenerationStatus.Pending, after.Status);
        Assert.Equal(AudioGenerationText.Hash("Câu hỏi đã sửa?"), after.ContentSha256);
        Assert.Equal(0, after.AttemptCount);
        Assert.NotEqual(before.Version, after.Version);
    }

    [Fact]
    public async Task EditingOtherFieldsKeepsReadyAudio()
    {
        var question = await CreateAsync();
        await MarkReadyAsync(question.QuestionId);

        await Questions().UpdateAsync(question.QuestionId, new UpdateQuestionRequest("  Câu hỏi?  ", ContractType.Single, ContractDifficulty.Hard, 2m,
            ExamTypeId: LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId));

        Assert.Equal(AudioGenerationStatus.Ready, (await SegmentAsync(question.QuestionId)).Status);
    }

    [Fact]
    public async Task EditingOptionTextResetsOnlyThatOption()
    {
        var question = await CreateAsync();
        var a = await OptionService().CreateAsync(new CreateQuestionOptionRequest(question.QuestionId, "A", true, 1));
        var b = await OptionService().CreateAsync(new CreateQuestionOptionRequest(question.QuestionId, "B", false, 2));
        await MarkReadyAsync(question.QuestionId);

        await OptionService().UpdateAsync(a.OptionId, new UpdateQuestionOptionRequest("A mới", true, 1));
        await OptionService().UpdateAsync(b.OptionId, new UpdateQuestionOptionRequest("B", true, 3));

        Assert.Equal(AudioGenerationStatus.Pending, (await SegmentAsync(question.QuestionId, a.OptionId)).Status);
        Assert.Equal(AudioGenerationStatus.Ready, (await SegmentAsync(question.QuestionId, b.OptionId)).Status);
        Assert.Equal(AudioGenerationStatus.Ready, (await SegmentAsync(question.QuestionId)).Status);
    }

    [Fact]
    public async Task ManualUploadWinsOverPendingGeneration()
    {
        var question = await CreateAsync();
        var storage = new FakeAudioStorage();

        await Audio(storage).UploadQuestionAsync(question.QuestionId, "voice.mp3", new MemoryStream(AudioApiTests.Mp3()), CancellationToken.None);

        var segment = await SegmentAsync(question.QuestionId);
        Assert.Equal(AudioGenerationStatus.Ready, segment.Status);
        Assert.StartsWith("audio/questions/", segment.AudioStorageKey);
        Assert.Null(segment.TtsCacheKey);
    }

    [Fact]
    public async Task ReuploadingTheSameRecordingAfterATextEditClearsPending()
    {
        var question = await CreateAsync();
        var audio = Audio(new FakeAudioStorage());
        await audio.UploadQuestionAsync(question.QuestionId, "voice.mp3", new MemoryStream(AudioApiTests.Mp3()), CancellationToken.None);
        await Questions().UpdateAsync(question.QuestionId, new UpdateQuestionRequest("Câu hỏi sửa chính tả?", ContractType.Single, ContractDifficulty.Easy, 1m,
            ExamTypeId: LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId));
        Assert.Equal(AudioGenerationStatus.Pending, (await SegmentAsync(question.QuestionId)).Status);

        // Identical bytes and file name take the replay path, which must still confirm the recording.
        var replay = await audio.UploadQuestionAsync(question.QuestionId, "voice.mp3", new MemoryStream(AudioApiTests.Mp3()), CancellationToken.None);

        Assert.False(replay.Created);
        Assert.Equal(AudioGenerationStatus.Ready, (await SegmentAsync(question.QuestionId)).Status);
        var bank = await new QuestionRepository(_db).GetBankQuestionAsync(question.QuestionId, CancellationToken.None);
        Assert.DoesNotContain(QuestionEligibility.Inspect(bank!, false).Errors, e => e.StartsWith("Audio", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DeletingGeneratedAudioKeepsTheSharedObjectAndRequeuesTheSegment()
    {
        var question = await CreateAsync();
        var storage = new FakeAudioStorage();
        var key = AudioGenerationText.StorageKey("audio", AudioGenerationText.Hash("Câu hỏi?"));
        storage.Objects[key] = new byte[] { 1 };
        _db.QuestionAudios.Add(new QuestionAudio { QuestionId = question.QuestionId, Bucket = "learnanble", ObjectKey = key, OriginalFileName = "tts.wav", ContentType = "audio/wav" });
        await MarkReadyAsync(question.QuestionId);

        await Audio(storage).RemoveQuestionAudioAsync(question.QuestionId);

        Assert.True(storage.Objects.ContainsKey(key));
        Assert.Equal(0, storage.Deletes);
        Assert.Equal(AudioGenerationStatus.Pending, (await SegmentAsync(question.QuestionId)).Status);
    }

    [Fact]
    public async Task ReplacingGeneratedAudioByHandNeverDeletesTheSharedObject()
    {
        var question = await CreateAsync();
        var storage = new FakeAudioStorage();
        var key = AudioGenerationText.StorageKey("audio", AudioGenerationText.Hash("Câu hỏi?"));
        storage.Objects[key] = new byte[] { 1 };
        _db.QuestionAudios.Add(new QuestionAudio { QuestionId = question.QuestionId, Bucket = "learnanble", ObjectKey = key, OriginalFileName = "tts.wav", ContentType = "audio/wav" });
        await MarkReadyAsync(question.QuestionId);

        await Audio(storage).UploadQuestionAsync(question.QuestionId, "voice.mp3", new MemoryStream(AudioApiTests.Mp3()), CancellationToken.None);

        Assert.True(storage.Objects.ContainsKey(key));
        Assert.Equal(0, storage.Deletes);
    }

    [Fact]
    public async Task ApprovalIsBlockedUntilGenerationIsReady()
    {
        var question = await CreateAsync();
        _db.QuestionAudios.Add(new QuestionAudio { QuestionId = question.QuestionId, Bucket = "learnanble", ObjectKey = "audio/old.mp3", OriginalFileName = "old.mp3" });
        await _db.SaveChangesAsync();
        var repository = new QuestionRepository(_db);

        var pending = QuestionEligibility.Inspect((await repository.GetBankQuestionAsync(question.QuestionId, CancellationToken.None))!, false);
        Assert.Contains("Audio is still being generated.", pending.Errors);

        (await _db.QuestionAudioGenerations.SingleAsync(g => g.QuestionId == question.QuestionId)).Status = AudioGenerationStatus.Failed;
        await _db.SaveChangesAsync();
        var failed = QuestionEligibility.Inspect((await repository.GetBankQuestionAsync(question.QuestionId, CancellationToken.None))!, false);
        Assert.Contains(failed.Errors, e => e.StartsWith("Audio generation failed", StringComparison.Ordinal));

        await MarkReadyAsync(question.QuestionId);
        var ready = QuestionEligibility.Inspect((await repository.GetBankQuestionAsync(question.QuestionId, CancellationToken.None))!, false);
        Assert.DoesNotContain(ready.Errors, e => e.StartsWith("Audio", StringComparison.Ordinal));
    }
}
