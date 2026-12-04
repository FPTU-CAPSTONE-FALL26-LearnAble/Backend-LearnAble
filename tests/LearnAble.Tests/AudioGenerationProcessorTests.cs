using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class FakeTtsClient : ITtsClient
{
    public bool Healthy { get; set; } = true;
    public List<string> Texts { get; } = new();
    public Func<string, CancellationToken, Task<TtsSynthesisResult>>? OnSynthesize { get; set; }

    public static TtsSynthesisResult Result(string text) =>
        new(System.Text.Encoding.UTF8.GetBytes("RIFF" + text), "audio/wav", AudioGenerationText.Hash(text), 2.5m, "ngoc_huyen", "model@1");

    public Task<TtsSynthesisResult> SynthesizeAsync(string text, string? voice, CancellationToken ct)
    {
        Texts.Add(text);
        return OnSynthesize?.Invoke(text, ct) ?? Task.FromResult(Result(text));
    }

    public Task<bool> IsHealthyAsync(CancellationToken ct) => Task.FromResult(Healthy);

    public Task<TtsVoicesDto> GetVoicesAsync(CancellationToken ct) => Task.FromResult(new TtsVoicesDto("ngoc_huyen", Array.Empty<TtsVoiceDto>()));
}

public sealed class AudioGenerationProcessorTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 9, 8, 0, 0, TimeSpan.Zero);
    private readonly DbContextOptions<LearnAbleDbContext> _options =
        new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
    private readonly FakeTtsClient _tts = new();
    private readonly FakeAudioStorage _storage = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly TtsSettings _settings = new() { Enabled = true, BaseUrl = "http://tts.test", MaxAttempts = 3, RetryBaseDelaySeconds = 30, UnavailableDelaySeconds = 60 };

    private AudioGenerationProcessor Processor()
    {
        var services = new ServiceCollection();
        // Same construction as production: the worker builds a context without a request scope.
        services.AddScoped<IAudioGenerationJobRepository>(_ => new AudioGenerationJobRepository(_options));
        var provider = services.BuildServiceProvider();
        return new AudioGenerationProcessor(provider.GetRequiredService<IServiceScopeFactory>(), _tts, _storage, Options.Create(_settings),
            Options.Create(new S3AudioSettings { BucketName = "bucket", KeyPrefix = "audio" }), _time, NullLogger<AudioGenerationProcessor>.Instance);
    }

    private async Task<(Question Question, QuestionOption Option)> SeedAsync(string questionText = "Thủ đô của Việt Nam là gì?", string optionText = "Hà Nội",
        AudioGenerationStatus status = AudioGenerationStatus.Pending)
    {
        await using var db = new LearnAbleDbContext(_options);
        await db.Database.EnsureCreatedAsync();
        var topic = await db.Topics.FirstAsync();
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var question = new Question
        {
            TopicId = topic.TopicId, CreatedBy = lecturer.UserId, QuestionType = QuestionType.Single, Content = questionText,
            ExamTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId
        };
        var option = new QuestionOption { QuestionId = question.QuestionId, Content = optionText, DisplayOrder = 1, IsCorrect = true };
        db.AddRange(question, option,
            new QuestionAudioGeneration { QuestionId = question.QuestionId, Status = status, ContentSha256 = AudioGenerationText.Hash(questionText), NextAttemptAt = Start, CreatedAt = Start },
            new QuestionAudioGeneration { QuestionId = question.QuestionId, OptionId = option.OptionId, Status = status, ContentSha256 = AudioGenerationText.Hash(optionText), NextAttemptAt = Start, CreatedAt = Start.AddSeconds(1) });
        await db.SaveChangesAsync();
        return (question, option);
    }

    private async Task<List<QuestionAudioGeneration>> GenerationsAsync()
    {
        await using var db = new LearnAbleDbContext(_options);
        return await db.QuestionAudioGenerations.AsNoTracking().OrderBy(g => g.CreatedAt).ToListAsync();
    }

    [Fact]
    public async Task CodingDescriptionsGenerateSeparateAudioAndAnInputEditOnlyRequeuesInput()
    {
        var (question, _) = await SeedAsync();
        await using var db = new LearnAbleDbContext(_options);
        var tracked = await db.Questions.SingleAsync(q => q.QuestionId == question.QuestionId);
        var coding = new LearnAble.BE.Services.Coding.CodingQuestionDefinition(
            "Read two integers.", "Print the sum.", "", "", 1, 3, 64000,
            [new("1 2", "3", 1, true), new("HIDDEN_CASE", "0", 1, false)]);
        tracked.QuestionType = QuestionType.Coding;
        tracked.CodingConfigurationJson = LearnAble.BE.Services.Coding.CodingQuestionRules.Write(coding);
        var scheduler = new QuestionAudioGenerationScheduler(new QuestionAudioGenerationRepository(db), _time);
        await scheduler.QueueCodingAsync(question.QuestionId, "CodingInput", "Input: Read two integers.", default);
        await scheduler.QueueCodingAsync(question.QuestionId, "CodingOutput", "Output: Print the sum.", default);
        await db.SaveChangesAsync();

        await Processor().RunOnceAsync(default);
        Assert.Contains("Input: Read two integers.", _tts.Texts);
        Assert.Contains("Output: Print the sum.", _tts.Texts);
        Assert.DoesNotContain(_tts.Texts, value => value.Contains("HIDDEN_CASE", StringComparison.Ordinal));
        await using var verify = new LearnAbleDbContext(_options);
        var audio = await verify.QuestionAudios.Where(a => a.QuestionId == question.QuestionId).ToDictionaryAsync(a => a.Segment);
        Assert.Equal(3, audio.Count);
        Assert.NotEqual(audio["CodingInput"].ObjectKey, audio["CodingOutput"].ObjectKey);

        var update = new QuestionAudioGenerationScheduler(new QuestionAudioGenerationRepository(verify), _time);
        await update.QueueCodingAsync(question.QuestionId, "CodingInput", "Input: Read one integer.", default);
        await update.QueueCodingAsync(question.QuestionId, "CodingOutput", "Output: Print the sum.", default);
        await verify.SaveChangesAsync();
        var jobs = await GenerationsAsync();
        Assert.Equal(AudioGenerationStatus.Pending, jobs.Single(g => g.Segment == "CodingInput").Status);
        Assert.Equal(AudioGenerationStatus.Ready, jobs.Single(g => g.Segment == "CodingOutput").Status);
    }

    [Fact]
    public async Task PendingSegmentsBecomeReadyAndArePublishedAsWavAudio()
    {
        var (question, option) = await SeedAsync();

        Assert.Equal(AudioGenerationPassResult.Processed, await Processor().RunOnceAsync(CancellationToken.None));

        // Option text is read as authored, without an "Answer A" label: options are shuffled per attempt.
        Assert.Equal(new[] { "Thủ đô của Việt Nam là gì?", "Hà Nội" }, _tts.Texts);
        var generations = await GenerationsAsync();
        Assert.All(generations, g =>
        {
            Assert.Equal(AudioGenerationStatus.Ready, g.Status);
            Assert.StartsWith("audio/tts/", g.AudioStorageKey);
            Assert.Equal(2.5m, g.AudioDurationSeconds);
            Assert.Equal("ngoc_huyen", g.Voice);
            Assert.Null(g.LockedUntil);
        });
        await using var db = new LearnAbleDbContext(_options);
        var questionAudio = await db.QuestionAudios.SingleAsync(a => a.QuestionId == question.QuestionId);
        var optionAudio = await db.QuestionOptionAudios.SingleAsync(a => a.OptionId == option.OptionId);
        Assert.Equal("audio/wav", questionAudio.ContentType);
        Assert.Equal($"audio/tts/{AudioGenerationText.Hash(question.Content)}.wav", questionAudio.ObjectKey);
        Assert.Equal("bucket", optionAudio.Bucket);
        Assert.Equal("audio/wav", _storage.ContentTypes[questionAudio.ObjectKey]);
        Assert.Equal(2, _storage.Uploads);
        Assert.Equal(AudioGenerationPassResult.Idle, await Processor().RunOnceAsync(CancellationToken.None));
    }

    [Fact]
    public async Task IdenticalTextReusesTheStoredObjectWithoutUploadingAgain()
    {
        await SeedAsync("Đúng", "Đúng");
        var processor = Processor();

        await processor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, _storage.Uploads);
        await using var db = new LearnAbleDbContext(_options);
        Assert.Equal((await db.QuestionAudios.SingleAsync()).ObjectKey, (await db.QuestionOptionAudios.SingleAsync()).ObjectKey);
        Assert.All(await GenerationsAsync(), g => Assert.Equal(AudioGenerationStatus.Ready, g.Status));
    }

    [Fact]
    public async Task ServerErrorsRetryWithBackoffAndFailAfterMaxAttempts()
    {
        await SeedAsync();
        _tts.OnSynthesize = (_, _) => throw new TtsException(TtsFailure.ServerError, "TTS failed (HTTP 500).");
        var processor = Processor();

        await processor.RunOnceAsync(CancellationToken.None);
        var first = (await GenerationsAsync())[0];
        Assert.Equal(AudioGenerationStatus.Pending, first.Status);
        Assert.Equal(1, first.AttemptCount);
        Assert.Equal(Start.AddSeconds(30), first.NextAttemptAt);
        Assert.Equal("TTS failed (HTTP 500).", first.LastError);
        Assert.Equal(AudioGenerationPassResult.Idle, await processor.RunOnceAsync(CancellationToken.None));

        _time.Now = Start.AddSeconds(31);
        await processor.RunOnceAsync(CancellationToken.None);
        Assert.Equal(Start.AddSeconds(31 + 60), (await GenerationsAsync())[0].NextAttemptAt);

        _time.Now = Start.AddMinutes(5);
        await processor.RunOnceAsync(CancellationToken.None);
        var failed = (await GenerationsAsync())[0];
        Assert.Equal(AudioGenerationStatus.Failed, failed.Status);
        Assert.Equal(3, failed.AttemptCount);
        await using var db = new LearnAbleDbContext(_options);
        Assert.False(await db.QuestionAudios.AnyAsync());
    }

    [Fact]
    public async Task UnavailableServiceKeepsSegmentsPendingWithoutSpendingAttempts()
    {
        await SeedAsync();
        _tts.OnSynthesize = (_, _) => throw new TtsException(TtsFailure.Unavailable, "TTS model is not ready (HTTP 503).");

        Assert.Equal(AudioGenerationPassResult.Unavailable, await Processor().RunOnceAsync(CancellationToken.None));

        var generations = await GenerationsAsync();
        Assert.Single(_tts.Texts);
        Assert.All(generations, g => Assert.Equal(AudioGenerationStatus.Pending, g.Status));
        Assert.Equal(0, generations[0].AttemptCount);
        Assert.Equal(Start.AddSeconds(60), generations[0].NextAttemptAt);
        Assert.Equal(Start, generations[1].NextAttemptAt);
    }

    [Fact]
    public async Task UnhealthyServiceIsNotCalledAndNothingIsClaimed()
    {
        await SeedAsync();
        var before = await GenerationsAsync();
        _tts.Healthy = false;

        Assert.Equal(AudioGenerationPassResult.Unavailable, await Processor().RunOnceAsync(CancellationToken.None));

        Assert.Empty(_tts.Texts);
        Assert.Equal(before.Select(g => (g.Status, g.Version)), (await GenerationsAsync()).Select(g => (g.Status, g.Version)));
    }

    [Fact]
    public async Task RejectedApiKeyPausesWithoutSpendingAttempts()
    {
        await SeedAsync();
        _tts.OnSynthesize = (_, _) => throw new TtsException(TtsFailure.Unauthorized, "TTS rejected the API key.");

        Assert.Equal(AudioGenerationPassResult.Unavailable, await Processor().RunOnceAsync(CancellationToken.None));

        var generation = (await GenerationsAsync())[0];
        Assert.Equal(AudioGenerationStatus.Pending, generation.Status);
        Assert.Equal(0, generation.AttemptCount);
    }

    [Fact]
    public async Task InvalidTextFailsImmediately()
    {
        await SeedAsync();
        _tts.OnSynthesize = (_, _) => throw new TtsException(TtsFailure.InvalidInput, "TTS rejected the request (HTTP 422): too long");

        await Processor().RunOnceAsync(CancellationToken.None);

        Assert.All(await GenerationsAsync(), g =>
        {
            Assert.Equal(AudioGenerationStatus.Failed, g.Status);
            Assert.Equal(1, g.AttemptCount);
            Assert.Contains("422", g.LastError);
        });
    }

    [Fact]
    public async Task StuckProcessingSegmentIsReclaimedOnlyAfterItsLeaseExpires()
    {
        await SeedAsync(status: AudioGenerationStatus.Processing);
        await using (var db = new LearnAbleDbContext(_options))
        {
            foreach (var generation in db.QuestionAudioGenerations)
            {
                generation.LockedUntil = Start.AddMinutes(1);
            }

            await db.SaveChangesAsync();
        }

        Assert.Equal(AudioGenerationPassResult.Idle, await Processor().RunOnceAsync(CancellationToken.None));

        _time.Now = Start.AddMinutes(2);
        Assert.Equal(AudioGenerationPassResult.Processed, await Processor().RunOnceAsync(CancellationToken.None));
        Assert.All(await GenerationsAsync(), g => Assert.Equal(AudioGenerationStatus.Ready, g.Status));
    }

    [Fact]
    public async Task EditDuringSynthesisDiscardsTheStaleResult()
    {
        var (question, _) = await SeedAsync();
        _tts.OnSynthesize = async (text, _) =>
        {
            // A lecturer edits the question while the TTS call is running.
            await using var db = new LearnAbleDbContext(_options);
            var generation = await db.QuestionAudioGenerations.SingleAsync(g => g.QuestionId == question.QuestionId && g.OptionId == null);
            generation.Status = AudioGenerationStatus.Pending;
            generation.Version = Guid.NewGuid();
            generation.ContentSha256 = AudioGenerationText.Hash("New text");
            await db.SaveChangesAsync();
            _tts.OnSynthesize = null;
            return FakeTtsClient.Result(text);
        };

        await Processor().RunOnceAsync(CancellationToken.None);

        await using var check = new LearnAbleDbContext(_options);
        Assert.False(await check.QuestionAudios.AnyAsync());
        var questionSegment = await check.QuestionAudioGenerations.SingleAsync(g => g.OptionId == null);
        Assert.Equal(AudioGenerationStatus.Pending, questionSegment.Status);
        Assert.Equal(AudioGenerationText.Hash("New text"), questionSegment.ContentSha256);
    }

    [Fact]
    public async Task ReplacingHandUploadedAudioDeletesOnlyThatObject()
    {
        var (question, option) = await SeedAsync();
        const string manualKey = "audio/questions/manual.mp3";
        const string sharedKey = "audio/tts/shared.wav";
        _storage.Objects[manualKey] = AudioApiTests.Mp3();
        _storage.Objects[sharedKey] = new byte[] { 1 };
        await using (var db = new LearnAbleDbContext(_options))
        {
            db.AddRange(
                new QuestionAudio { QuestionId = question.QuestionId, Bucket = "bucket", ObjectKey = manualKey, OriginalFileName = "q.mp3", ContentType = "audio/mpeg" },
                new QuestionOptionAudio { OptionId = option.OptionId, Bucket = "bucket", ObjectKey = sharedKey, OriginalFileName = "o.wav", ContentType = "audio/wav" });
            await db.SaveChangesAsync();
        }

        await Processor().RunOnceAsync(CancellationToken.None);

        Assert.False(_storage.Objects.ContainsKey(manualKey));
        Assert.True(_storage.Objects.ContainsKey(sharedKey));
        await using var check = new LearnAbleDbContext(_options);
        Assert.Equal(1, await check.QuestionAudios.CountAsync());
        Assert.StartsWith("audio/tts/", (await check.QuestionAudios.SingleAsync()).ObjectKey);
    }

    [Fact]
    public async Task CompletedAudioWithdrawsApprovalOfAnActiveQuestion()
    {
        var (question, _) = await SeedAsync();
        await using (var db = new LearnAbleDbContext(_options))
        {
            (await db.Questions.SingleAsync(q => q.QuestionId == question.QuestionId)).Status = QuestionStatus.Active;
            await db.SaveChangesAsync();
        }

        await Processor().RunOnceAsync(CancellationToken.None);

        await using var check = new LearnAbleDbContext(_options);
        Assert.Equal(QuestionStatus.Draft, (await check.Questions.SingleAsync(q => q.QuestionId == question.QuestionId)).Status);
    }

    [Fact]
    public async Task ShutdownReturnsTheSegmentToPendingWithoutSpendingAnAttempt()
    {
        await SeedAsync();
        using var shutdown = new CancellationTokenSource();
        _tts.OnSynthesize = async (_, ct) =>
        {
            shutdown.Cancel();
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Processor().RunOnceAsync(shutdown.Token));

        var generation = (await GenerationsAsync())[0];
        Assert.Equal(AudioGenerationStatus.Pending, generation.Status);
        Assert.Equal(0, generation.AttemptCount);
        Assert.Null(generation.LockedUntil);
    }

    [Fact]
    public async Task StorageOutageKeepsSegmentPending()
    {
        await SeedAsync();
        _storage.FailUpload = true;

        Assert.Equal(AudioGenerationPassResult.Unavailable, await Processor().RunOnceAsync(CancellationToken.None));

        var generation = (await GenerationsAsync())[0];
        Assert.Equal(AudioGenerationStatus.Pending, generation.Status);
        Assert.Equal(0, generation.AttemptCount);
        Assert.Equal("Audio storage is unavailable.", generation.LastError);
    }
    [Fact]
    public async Task Images_Are_Read_In_Order_And_An_Image_Edit_Discards_In_Flight_Narration()
    {
        var seeded = await SeedAsync();
        Guid imageId;
        await using (var db = new LearnAbleDbContext(_options))
        {
            var image = new QuestionImage { QuestionId = seeded.Question.QuestionId, Bucket = "bucket", ObjectKey = "image.png",
                ContentType = "image/png", SizeBytes = 1, ContentSha256 = new string('a', 64), Width = 12, Height = 8,
                Description = "Original diagram", DisplayOrder = 1 };
            imageId = image.ImageId;
            db.Add(image);
            await db.SaveChangesAsync();
        }
        _tts.OnSynthesize = async (text, cancellationToken) =>
        {
            if (text.Contains("Original diagram", StringComparison.Ordinal))
            {
                await using var db = new LearnAbleDbContext(_options);
                var question = await db.Questions.Include(question => question.Images).SingleAsync(question => question.QuestionId == seeded.Question.QuestionId);
                question.Images.Single(image => image.ImageId == imageId).Description = "Updated diagram";
                var scheduler = new QuestionAudioGenerationScheduler(new QuestionAudioGenerationRepository(db), _time);
                await scheduler.QueueIfChangedAsync(question.QuestionId, null, QuestionSpokenText.Compose(question), cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            return FakeTtsClient.Result(text);
        };
        await Processor().RunOnceAsync(default);
        Assert.Contains(_tts.Texts, text => text.Contains("Mô tả hình 1: Original diagram", StringComparison.Ordinal));
        await using (var db = new LearnAbleDbContext(_options))
        {
            Assert.False(await db.QuestionAudios.AnyAsync(audio => audio.QuestionId == seeded.Question.QuestionId));
            Assert.Equal(AudioGenerationStatus.Pending, (await db.QuestionAudioGenerations.SingleAsync(generation => generation.QuestionId == seeded.Question.QuestionId && generation.OptionId == null)).Status);
        }
        _tts.OnSynthesize = null;
        await Processor().RunOnceAsync(default);
        Assert.Contains(_tts.Texts, text => text.Contains("Mô tả hình 1: Updated diagram", StringComparison.Ordinal));
        await using var completed = new LearnAbleDbContext(_options);
        var narration = await completed.QuestionAudioGenerations.SingleAsync(generation => generation.QuestionId == seeded.Question.QuestionId && generation.OptionId == null);
        Assert.Equal(AudioGenerationStatus.Ready, narration.Status);
    }

}
