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

        public SealedExamPaperService Service(Guid? actor = null, string role = "Lecturer", IExamKeyProtector? keyProtector = null, IExamPaperScenarioService? scenario = null) => new(
            new ExamPaperVersionRepository(Db),
            new ExamAuthoringRepository(Db),
            Storage,
            new ExamPackageCipher(keyProtector ?? Keys),
            new Access(University, actor ?? Actor, role),
            Options.Create(new LearnAble.BE.Services.Settings.SealedExamSettings { Bucket = "sealed" }),
            NullLogger<SealedExamPaperService>.Instance,
            scenario: scenario
        );
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task ScenarioIsCopiedToVersionedSealedStorageAndRetainsQuestionOrder()
    {
        await using var fixture = new Fixture();
        await fixture.Initialize();
        fixture.Paper.Scenario = "Original scenario";
        fixture.Paper.Instructions = "Answer in order";
        fixture.Paper.PreserveQuestionOrder = true;
        fixture.Paper.ExamSubject.ShuffleQuestions = true;
        fixture.Storage.Sources["scenario.wav"] = [4, 5, 6];
        var hash = Convert.ToHexString(SHA256.HashData(new byte[] { 4, 5, 6 }));
        var snapshot = new ExamScenarioSnapshot(fixture.Paper.Scenario, fixture.Paper.Instructions, true,
            new ExamAudio("source", "scenario.wav", "scenario.wav", "audio/wav", 3, hash));
        var scenarios = new Mock<IExamPaperScenarioService>();
        scenarios.Setup(x => x.FreezeAsync(fixture.Paper, It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        await fixture.Db.SaveChangesAsync();
        var service = fixture.Service(scenario: scenarios.Object);
        var version = await service.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default);
        var content = await service.ReadAsync(version.VersionId, default);
        Assert.Null(fixture.Paper.Scenario);
        Assert.Null(fixture.Paper.ScenarioSnapshot);
        Assert.False(content.ShuffleQuestions);
        Assert.Equal("Answer in order", content.Instructions);
        Assert.Equal("Original scenario", content.Scenario!.Content);
        Assert.NotNull(content.Scenario.Audio!.StorageVersionId);
        Assert.NotEqual("scenario.wav", content.Scenario.Audio.ObjectKey);
        await service.ValidateAssetsAsync(content, default);
        Assert.Contains("versionId=", (await service.PreviewScenarioAudioAsync(fixture.Paper.ExamPaperId, version.VersionId, default)).Url);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => fixture.Service(actor: Guid.NewGuid()).PreviewScenarioAudioAsync(fixture.Paper.ExamPaperId, version.VersionId, default));
        fixture.Paper.Scenario = "Changed draft text";
        Assert.Equal("Original scenario", (await service.ReadAsync(version.VersionId, default)).Scenario!.Content);
    }

    [Fact]
    public async Task ShiftImageCanBeReplacedAndRemovedOnlyByExaminerInItsUniversity()
    {
        await using var fixture = new Fixture();
        await fixture.Initialize();
        var room = new ExamRoom { UniversityId = fixture.University, Name = "Image test room" };
        var shift = new ExamShift
        {
            ExamRoom = room,
            SharedExamSubject = fixture.Paper.ExamSubject,
            StartsAt = DateTimeOffset.UtcNow.AddDays(1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(1).AddHours(2)
        };
        fixture.Db.Add(shift);
        await fixture.Db.SaveChangesAsync();
        var objects = new Dictionary<string, byte[]>();
        var storage = new Mock<IQuestionImageStorage>();
        storage.Setup(x => x.UploadAsync("test-shift-images", It.IsAny<string>(), It.IsAny<Stream>(), "image/png", It.IsAny<CancellationToken>()))
            .Callback<string, string, Stream, string, CancellationToken>((_, key, stream, _, _) =>
            {
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                objects.Add(key, copy.ToArray());
            })
            .Returns(Task.CompletedTask);
        storage.Setup(x => x.GetReadUrlAsync("test-shift-images", It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, string key, DateTimeOffset _, CancellationToken _) => "https://s3.example/" + key);
        storage.Setup(x => x.DeleteAsync("test-shift-images", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, CancellationToken>((_, key, _) => objects.Remove(key))
            .Returns(Task.CompletedTask);
        ExamShiftLifecycleService Service(Guid university) => new(new ExamShiftLifecycleRepository(fixture.Db),
            new ExamSchedulingRepository(fixture.Db), new ExamAuthoringRepository(fixture.Db),
            Mock.Of<IExamSchedulingService>(), fixture.Service(), Mock.Of<IExamScheduleNotificationService>(),
            new Access(university, fixture.Actor, "Examiner"), TimeProvider.System, imageStorage: storage.Object,
            imageSettings: Options.Create(new LearnAble.BE.Services.Settings.QuestionImageSettings { BucketName = "test-shift-images" }));
        static MemoryStream Png(SkiaSharp.SKColor color)
        {
            using var bitmap = new SkiaSharp.SKBitmap(2, 2);
            bitmap.Erase(color);
            using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            return new MemoryStream(data.ToArray());
        }

        var service = Service(fixture.University);
        Assert.False((await service.GetAsync(shift.ExamShiftId, default)).HasImage);
        using var invalid = new MemoryStream([1, 2, 3]);
        await Assert.ThrowsAsync<QuestionImageException>(() => service.SetImageAsync(shift.ExamShiftId,
            shift.Revision, "invalid.png", invalid, default));
        using var first = Png(SkiaSharp.SKColors.Red);
        var added = await service.SetImageAsync(shift.ExamShiftId, shift.Revision, "first.png", first, default);
        Assert.True(added.HasImage);
        var firstKey = Assert.Single(objects).Key;
        using var second = Png(SkiaSharp.SKColors.Blue);
        var replaced = await service.SetImageAsync(shift.ExamShiftId, added.Revision, "second.png", second, default);
        var current = Assert.Single(objects);
        Assert.NotEqual(firstKey, current.Key);
        var reference = await fixture.Db.Set<ExamShiftImage>().SingleAsync();
        Assert.Equal("test-shift-images", reference.Bucket);
        Assert.Equal(current.Key, reference.ObjectKey);
        Assert.Equal("https://s3.example/" + current.Key, await service.GetImageUrlAsync(shift.ExamShiftId, default));
        using var decoded = SkiaSharp.SKBitmap.Decode(current.Value);
        Assert.Equal(SkiaSharp.SKColors.Blue, decoded.GetPixel(0, 0));
        await Assert.ThrowsAsync<ExamAuthoringException>(() => Service(Guid.NewGuid()).GetImageUrlAsync(shift.ExamShiftId, default));
        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.RemoveImageAsync(shift.ExamShiftId, added.Revision, default));

        storage.Setup(x => x.UploadAsync("test-shift-images", It.IsAny<string>(), It.IsAny<Stream>(), "image/png", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LearnAble.BE.Repositories.Exceptions.FileStorageException());
        using var failedReplacement = Png(SkiaSharp.SKColors.Red);
        await Assert.ThrowsAsync<LearnAble.BE.Repositories.Exceptions.FileStorageException>(() =>
            service.SetImageAsync(shift.ExamShiftId, replaced.Revision, "failed.png", failedReplacement, default));
        Assert.Equal(current.Key, Assert.Single(objects).Key);
        Assert.Equal("https://s3.example/" + current.Key, await service.GetImageUrlAsync(shift.ExamShiftId, default));

        var removed = await service.RemoveImageAsync(shift.ExamShiftId, replaced.Revision, default);
        Assert.False(removed.HasImage);
        Assert.Empty(objects);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.GetImageUrlAsync(shift.ExamShiftId, default));
    }

    [Fact]
    public async Task CodingHiddenTestsAreStoredInsideSealedPaperAndReadBySnapshotId()
    {
        await using var fixture = new Fixture();
        await fixture.Initialize();
        var row = Assert.Single(fixture.Paper.Questions);
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        var frozen = JsonSerializer.Deserialize<FrozenQuestion>(row.QuestionSnapshot, json)! with
        {
            QuestionType = LearnAble.BE.Services.Enums.QuestionType.Coding,
            ReferenceAnswer = null,
            GradingCriteria = null,
            MaxWords = null,
            Coding = new("Read", "Print", "", "", 2, 5, 128000,
                [new("example", "example", 1, true), new("SEALED-HIDDEN", "expected", 1, false)])
        };
        row.QuestionSnapshot = JsonSerializer.Serialize(frozen, json);
        await fixture.Db.SaveChangesAsync();
        var service = fixture.Service();
        var missing = await Assert.ThrowsAsync<ExamAuthoringException>(() =>
            service.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default));
        Assert.Contains("Coding Input and Output audio are required", missing.Message, StringComparison.Ordinal);
        fixture.Storage.Sources["coding-input.mp3"] = [1, 2, 3];
        fixture.Storage.Sources["coding-output.mp3"] = [1, 2, 3];
        row.QuestionSnapshot = JsonSerializer.Serialize(frozen with
        {
            CodingInputAudio = frozen.Audio with { ObjectKey = "coding-input.mp3" },
            CodingOutputAudio = frozen.Audio with { ObjectKey = "coding-output.mp3" }
        }, json);
        await fixture.Db.SaveChangesAsync();
        await service.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default);
        Assert.DoesNotContain("SEALED-HIDDEN", row.QuestionSnapshot, StringComparison.Ordinal);
        var snapshot = await fixture.Service().ReadQuestionAsync(row.QuestionSnapshot, row.ExamQuestionId, default);
        Assert.Contains(snapshot.Coding!.TestCases, test => test.Input == "SEALED-HIDDEN");
        Assert.NotNull(snapshot.CodingInputAudio?.StorageVersionId);
        Assert.NotNull(snapshot.CodingOutputAudio?.StorageVersionId);
    }

    [Fact]
    public async Task Server_Key_Sealed_Paper_Survives_New_Service_And_Key_Rotation()
    {
        await using var fixture = new Fixture();
        await fixture.Initialize();
        var settings = new ExamSealingSettings
        {
            Provider = "ServerKey", ActiveKeyId = "v1",
            Keys = new(StringComparer.Ordinal) { ["v1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) }
        };
        var writer = fixture.Service(keyProtector: new ServerExamKeyProtector(Options.Create(settings)));
        var metadata = await writer.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default);
        var persisted = await fixture.Db.Set<ExamPaperVersion>().SingleAsync();
        Assert.Equal("serverkey:v1", persisted.KeyId);
        settings.Keys["v2"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        settings.ActiveKeyId = "v2";
        var reader = fixture.Service(keyProtector: new ServerExamKeyProtector(Options.Create(settings)));
        var preview = await reader.PreviewAsync(fixture.Paper.ExamPaperId, metadata.VersionId, default);
        Assert.Equal("secret content", Assert.Single(preview.Questions).Snapshot.Content);
        var retry = await reader.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default);
        Assert.Equal(metadata.VersionId, retry.VersionId);
        Assert.Single(await fixture.Db.Set<ExamPaperVersion>().ToListAsync());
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

    [Fact]
    public async Task SharedShiftUsesOneVersionForEveryRoomAndConsumedVersionCannotReturnToPool()
    {
        await using var f = new Fixture();
        await f.Initialize();
        var sealedService = f.Service();
        var version = await sealedService.SealAsync(f.Paper.ExamPaperId, f.Paper.RowVersion, default);
        await sealedService.TransitionAsync(f.Paper.ExamPaperId, version.VersionId, version.Revision, true, default);
        var rooms = new[]
        {
            new ExamRoom
            {
                UniversityId = f.University,
                Name = "A"
            },
            new ExamRoom
            {
                UniversityId = f.University,
                Name = "B"
            }
        };
        f.Db.AddRange(rooms);
        await f.Db.SaveChangesAsync();
        var clock = new Clock(DateTimeOffset.UtcNow);
        var start = clock.Now.AddDays(1);
        var scheduling = new ExamSchedulingRepository(f.Db);
        var checks = new Mock<IExamSchedulingService>();
        checks.Setup(s => s.ValidateScheduleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ExamScheduleValidationDto(true, []));
        var notifications = new Mock<IExamScheduleNotificationService>();
        var service = new ExamShiftLifecycleService(new ExamShiftLifecycleRepository(f.Db), scheduling, new ExamAuthoringRepository(f.Db), checks.Object, sealedService, notifications.Object, new Access(f.University, Guid.NewGuid(), "Examiner"), clock);
        var shift = await service.CreateAsync(new(
            f.Paper.ExamSubjectId,
            "Shared",
            start,
            start.AddHours(3),
            start,
            start.AddMinutes(10),
            rooms.Select(r => r.ExamRoomId).ToList()
        ), default);
        Assert.Equal(2, shift.ScheduleIds.Count);
        var operation = Guid.NewGuid();
        var selection = await service.ReserveAsync(shift.ShiftId, operation, shift.Revision, default);
        Assert.Equal(selection.SelectionId, (await service.ReserveAsync(shift.ShiftId, operation, 0, default)).SelectionId);
        shift = await service.GetAsync(shift.ShiftId, default);
        shift = await service.PublishAsync(shift.ShiftId, shift.Revision, default);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.ReleaseAsync(shift.ShiftId, shift.Revision, default));
        clock.Now = start;
        var asset = f.Storage.Data.Keys.First(k => k.Key.Contains("/audio/", StringComparison.Ordinal));
        var bytes = f.Storage.Data[asset];
        f.Storage.Data.Remove(asset);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.OpenAsync(shift.ShiftId, shift.Revision, default));
        Assert.All(await f.Db.ExamSchedules.ToListAsync(), s => Assert.Equal(ExamScheduleStatus.Published, s.Status));
        Assert.Null((await service.SelectionAsync(shift.ShiftId, default))!.ConsumedAt);
        f.Storage.Data[asset] = bytes;
        var schedules = await f.Db.ExamSchedules.ToListAsync();
        // Exercise the second room: it must not accidentally use the legacy primary-room link.
        var second = schedules.Single(s => s.RoomId == rooms[1].ExamRoomId);
        var studentUser = new AppUser
        {
            UniversityId = f.University,
            Role = UserRole.Student,
            Status = UserStatus.Active
        };
        var student = new StudentProfile
        {
            AppUser = studentUser,
            EnrollmentStatus = EnrollmentStatus.Studying
        };
        var lecturerUser = new AppUser
        {
            UserId = f.Actor,
            UniversityId = f.University,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active
        };
        var lecturer = new LecturerProfile
        {
            AppUser = lecturerUser
        };
        var enrollment = new ExamEnrollment
        {
            ExamScheduleId = second.ExamScheduleId,
            Student = student
        };
        var seat = new RoomSeat
        {
            ExamRoomId = rooms[1].ExamRoomId,
            HasComputer = true,
            IsAvailable = true
        };
        var sheet = new StudentExamSheet
        {
            Enrollment = enrollment,
            Seat = seat
        };
        var assignment = new InvigilatorAssignment
        {
            ExamScheduleId = second.ExamScheduleId,
            Lecturer = lecturer,
            AssignmentRole = InvigilatorRole.Chief
        };
        f.Db.AddRange(student, lecturer, enrollment, seat, sheet, assignment);
        await f.Db.SaveChangesAsync();
        var attemptRepository = new ExamAttemptRepository(f.Db);
        var roomRepository = new ExamRoomOperationRepository(f.Db);
        var resultRepository = new ExamResultRepository(f.Db);
        var attempts = new ExamAttemptService(attemptRepository, roomRepository, Mock.Of<IExamObjectStorage>(), clock, resultRepository, sealedService);
        await Assert.ThrowsAsync<ExamAttemptException>(() => attempts.StartAsync(second.ExamScheduleId, student.UserId, default));
        var attendanceFinalizer = new ExamAttendanceFinalizationService(
            new SharedAttendanceFinalizationRepository(f.Db), clock, NullLogger<ExamAttendanceFinalizationService>.Instance);
        var operations = new ExamRoomOperationService(roomRepository, new ExamAttemptStatusReader(attemptRepository), clock, attendanceFinalizer);
        await operations.CheckInAsync(second.ExamScheduleId, enrollment.EnrollmentId, f.Actor, default);
        shift = await service.OpenAsync(shift.ShiftId, shift.Revision, default);
        schedules = await f.Db.ExamSchedules.ToListAsync();
        Assert.All(schedules, s =>
        {
            Assert.Equal(ExamScheduleStatus.Open, s.Status);
            Assert.Equal(f.Paper.ExamPaperId, s.ExamPaperId);
        });
        Assert.Equal(2, schedules.Select(s => s.RoomId).Distinct().Count());
        Assert.NotNull((await service.SelectionAsync(shift.ShiftId, default))!.ConsumedAt);
        Assert.Equal(PaperVersionStatus.Consumed, (await f.Db.Set<ExamPaperVersion>().SingleAsync()).Status);
        var referenceExam = f.Paper.ExamSubject;
        var filter = new LearnAble.BE.Repositories.Queries.CompatibleExamPaperFilter(f.University, referenceExam.SubjectId, referenceExam.ExamTypeId, referenceExam.SemesterId, referenceExam.DurationMinutes, 5, referenceExam.PassScore, referenceExam.ScoringPolicy, referenceExam.ShuffleQuestions, referenceExam.ShuffleOptions, referenceExam.CameraRequired, referenceExam.CameraUnavailablePolicy);
        Assert.Empty(await new ExamShiftLifecycleRepository(f.Db).GetAvailablePaperVersionsAsync(filter, default));
        Assert.Equal(shift.OpenedAt, (await service.OpenAsync(shift.ShiftId, 0, default)).OpenedAt);
        clock.Now = start.AddSeconds(1);
        var started = await attempts.StartAsync(second.ExamScheduleId, student.UserId, default);
        Assert.Equal("secret content", Assert.Single(started.Session.Questions).Content);
        Assert.Equal(2, started.Session.SnapshotVersion);
        Assert.Contains("versionId=", started.Session.Questions[0].Audio!.Url);
        var stored = await f.Db.ExamAttempts.SingleAsync();
        Assert.Equal(version.VersionId, stored.PaperVersionId);
        Assert.DoesNotContain("secret", (await f.Db.AttemptQuestionSnapshots.SingleAsync()).ContentSnapshot);
        await attempts.SubmitAsync(stored.AttemptId, student.UserId, new(Guid.NewGuid(), []), default);
        await operations.CheckOutAsync(second.ExamScheduleId, enrollment.EnrollmentId, f.Actor, default);
        clock.Now = start.AddHours(4);
        await operations.CloseAsync(second.ExamScheduleId, f.Actor, default);
        var examiner = new AppUser
        {
            UniversityId = f.University,
            Role = UserRole.Examiner,
            Status = UserStatus.Active
        };
        f.Db.Add(examiner);
        await f.Db.SaveChangesAsync();
        var results = new ExamResultService(resultRepository, new LearnAble.BE.Services.Exams.ExamGradingEngine(), attempts, clock, sealedService);
        var current = await f.Db.ExamSchedules.SingleAsync(s => s.ExamScheduleId == second.ExamScheduleId);
        await results.AutoGradeAsync(second.ExamScheduleId, examiner.UserId, current.ResultsRevision, default);
        var detail = await results.GetDetailAsync(stored.AttemptId, examiner.UserId, false, default);
        Assert.Equal("secret answer", Assert.Single(detail.Questions).ReferenceAnswer);
        var primary = schedules.Single(s => s.RoomId == rooms[0].ExamRoomId);
        var chiefUser = new AppUser
        {
            UniversityId = f.University,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active
        };
        var chief = new LecturerProfile
        {
            AppUser = chiefUser
        };
        f.Db.Add(new InvigilatorAssignment { ExamScheduleId = primary.ExamScheduleId, Lecturer = chief, AssignmentRole = InvigilatorRole.Chief });
        await f.Db.SaveChangesAsync();
        await operations.CloseAsync(primary.ExamScheduleId, chief.UserId, default);
        Assert.Equal("Closed", (await service.GetAsync(shift.ShiftId, default)).Status);
        Assert.Equal(PaperVersionStatus.Consumed, (await f.Db.Set<ExamPaperVersion>().SingleAsync()).Status);
    }
    [Fact]
    public async Task Sealed_Images_Keep_Pinned_Versions_And_Clone_Independently()
    {
        await using var fixture = new Fixture();
        await fixture.Initialize();
        var row = Assert.Single(fixture.Paper.Questions);
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        var frozen = JsonSerializer.Deserialize<FrozenQuestion>(row.QuestionSnapshot, options)!;
        var bytes = QuestionImageApiTests.ImageBytes();
        var image = new ExamImage(Guid.NewGuid(), "A diagram sealed with the question", 1, 12, 8,
            new ExamAsset("source", "diagram.png", "diagram.png", "image/png", bytes.Length,
                Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()));
        row.QuestionSnapshot = JsonSerializer.Serialize(frozen with { SchemaVersion = 2, Images = new[] { image } }, options);
        fixture.Storage.Sources["diagram.png"] = bytes;
        await fixture.Db.SaveChangesAsync();
        var service = fixture.Service();
        var version = await service.SealAsync(fixture.Paper.ExamPaperId, fixture.Paper.RowVersion, default);
        var content = await service.ReadAsync(version.VersionId, default);
        await service.ValidateAssetsAsync(content, default);
        var sealedImage = Assert.Single(Assert.Single(content.Questions).Snapshot.Images!);
        Assert.NotNull(sealedImage.Asset.StorageVersionId);
        Assert.NotEqual(image.Asset.ObjectKey, sealedImage.Asset.ObjectKey);
        fixture.Storage.Sources["diagram.png"] = new byte[] { 4, 5, 6 };
        Assert.Equal(bytes, fixture.Storage.Data[new(sealedImage.Asset.Bucket, sealedImage.Asset.ObjectKey, sealedImage.Asset.StorageVersionId!)]);
        var view = await service.PreviewImageAsync(fixture.Paper.ExamPaperId, version.VersionId, row.ExamQuestionId, image.ImageId, default);
        Assert.Equal("A diagram sealed with the question", view.Description);
        await Assert.ThrowsAsync<ExamAuthoringException>(() => fixture.Service(Guid.NewGuid()).PreviewImageAsync(
            fixture.Paper.ExamPaperId, version.VersionId, row.ExamQuestionId, image.ImageId, default));
        var draft = await service.CreateDraftAsync(fixture.Paper.ExamPaperId, version.VersionId, default);
        var draftImage = Assert.Single(Assert.Single(draft.Questions).Snapshot.Images!);
        Assert.NotEqual(sealedImage.Asset.ObjectKey, draftImage.Asset.ObjectKey);
        Assert.Equal(bytes, fixture.Storage.Data[new(draftImage.Asset.Bucket, draftImage.Asset.ObjectKey, draftImage.Asset.StorageVersionId!)]);
        var second = await service.SealAsync(draft.ExamPaperId, draft.Revision, default);
        await service.ValidateAssetsAsync(await service.ReadAsync(second.VersionId, default), default);
        fixture.Storage.Data.Remove(new(sealedImage.Asset.Bucket, sealedImage.Asset.ObjectKey, sealedImage.Asset.StorageVersionId!));
        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.ValidateAssetsAsync(content, default));
        await service.ValidateAssetsAsync(await service.ReadAsync(second.VersionId, default), default);
    }

}
