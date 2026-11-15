using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ProctoringRecordingApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), "learnable-proctoring-tests-" + Guid.NewGuid().ToString("N"));
    internal RoomOperationClock Clock { get; } = new();
    internal sealed record Scenario(ExamAttemptTests.Scenario Exam, Guid AttemptId, Guid RecordingId, Guid ClientRecordingId);

    public ProctoringRecordingApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Proctoring:Enabled"] = "true",
                ["Storage:Provider"] = "Local",
                ["Storage:LocalRootPath"] = _storageRoot
            }));
            builder.ConfigureServices(services =>
            {
                // Minimal-host startup can select S3 before the test configuration callbacks run.
                // Replace the binding explicitly so these tests never use ambient AWS configuration.
                services.RemoveAll<IProctoringRecordingStorage>();
                services.AddSingleton<IProctoringRecordingStorage, LocalProctoringRecordingStorage>();
                services.PostConfigure<ProctoringStorageSettings>(settings => settings.LocalRootPath = _storageRoot);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
                foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                    descriptor.ImplementationType == typeof(ProctoringMaintenanceWorker)).ToList())
                {
                    services.Remove(descriptor);
                }
            });
        });
        _client = _application.CreateClient();
    }

    internal static byte[] Video(bool audio = false)
    {
        return File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", audio ? "proctoring-with-audio.mp4" : "proctoring-silent.mp4"));
    }

    internal async Task<Scenario> Setup(bool consent = true, bool startRecording = true)
    {
        using var attempts = new ExamAttemptTests(_factory);
        var exam = await attempts.SetupAsync();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.Include(item => item.ExamSubject).SingleAsync(item => item.ExamScheduleId == exam.ScheduleId);
            var subject = schedule.ExamSubject;
            subject.CameraRequired = true;
            subject.CameraUnavailablePolicy = CameraUnavailablePolicy.Block;
            foreach (var seat in await db.RoomSeats.Where(seat => db.StudentExamSheets.Any(sheet =>
                sheet.SeatId == seat.SeatId && sheet.Enrollment.ExamScheduleId == exam.ScheduleId)).ToListAsync())
            {
                seat.HasCamera = true;
            }
            await db.SaveChangesAsync();
        }
        if (consent)
        {
            await Data(await Send(exam.Student, HttpMethod.Post, $"/me/exam-schedules/{exam.ScheduleId}/recording-consent",
                new { accepted = true, policyVersion = "recording-policy-v1" }));
        }
        if (!consent)
        {
            return new Scenario(exam, Guid.Empty, Guid.Empty, Guid.NewGuid());
        }
        var session = await Data(await Send(exam.Student, HttpMethod.Post, $"/me/exam-schedules/{exam.ScheduleId}/attempt"), HttpStatusCode.Created);
        var attemptId = session.GetProperty("attemptId").GetGuid();
        var clientRecordingId = Guid.NewGuid();
        if (!startRecording)
        {
            return new Scenario(exam, attemptId, Guid.Empty, clientRecordingId);
        }
        var recording = await Data(await Send(exam.Student, HttpMethod.Post, $"/exam-attempts/{attemptId}/recordings", new { clientRecordingId }), HttpStatusCode.Created);
        return new Scenario(exam, attemptId, recording.GetProperty("recordingId").GetGuid(), clientRecordingId);
    }

    internal Task<HttpResponseMessage> Send(AppUser actor, HttpMethod method, string path, object? body = null, byte[]? raw = null)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        var jwt = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests",
            Audience = "AudioTests",
            AccessTokenExpiryMinutes = 60
        }));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(
            actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (raw is not null)
        {
            request.Content = new ByteArrayContent(raw);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
        }
        else if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return _client.SendAsync(request);
    }

    internal static async Task<JsonElement> Data(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{response.StatusCode}: {content}");
        return JsonDocument.Parse(content).RootElement.GetProperty("data").Clone();
    }

    internal Task<HttpResponseMessage> Register(Scenario scenario, int sequence, byte[]? bytes = null, long? offsetMs = null)
    {
        bytes ??= Video();
        return Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/segments/upload-url", new
        {
            sequenceNumber = sequence,
            contentType = "video/mp4",
            sizeBytes = bytes.Length,
            sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            startedOffsetMs = offsetMs ?? (sequence - 1) * 1000,
            durationMs = 1000
        });
    }

    internal async Task UploadAndComplete(Scenario scenario, int sequence = 1, byte[]? bytes = null)
    {
        bytes ??= Video();
        await Data(await Register(scenario, sequence, bytes));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(scenario.Exam.Student, HttpMethod.Put,
            $"/proctoring-recordings/{scenario.RecordingId}/segments/{sequence}/content", raw: bytes)).StatusCode);
        await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/segments/{sequence}/complete"));
    }

    [Fact]
    public async Task Consent_Is_Required_And_Snapshotted_And_Session_Creation_Is_Idempotent()
    {
        var scenario = await Setup(consent: false);
        var policy = await Data(await Send(scenario.Exam.Student, HttpMethod.Get, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/recording-policy"));
        Assert.True(policy.GetProperty("recordingRequired").GetBoolean());
        Assert.False(policy.GetProperty("consentAccepted").GetBoolean());
        var denied = await Send(scenario.Exam.Student, HttpMethod.Post, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/attempt");
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        Assert.Contains("RECORDING_CONSENT_REQUIRED", await denied.Content.ReadAsStringAsync());
        var valid = await Setup();
        var retry = await Data(await Send(valid.Exam.Student, HttpMethod.Post, $"/exam-attempts/{valid.AttemptId}/recordings", new { valid.ClientRecordingId }));
        Assert.Equal(valid.RecordingId, retry.GetProperty("recordingId").GetGuid());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var attempt = await db.ExamAttempts.SingleAsync(item => item.AttemptId == valid.AttemptId);
        Assert.True(attempt.RecordingRequired);
        Assert.Equal(30, attempt.RecordingRetentionDays);
        Assert.Equal(600, attempt.RecordingUploadGraceSeconds);
        Assert.Equal("recording-policy-v1", attempt.RecordingPolicyVersion);
        Assert.Equal(1, await db.ProctoringRecordings.CountAsync(item => item.AttemptId == valid.AttemptId));
    }

    [Fact]
    public async Task Real_Video_Upload_Recovery_Completion_And_Playback_Work_Without_Public_Files()
    {
        var scenario = await Setup();
        await UploadAndComplete(scenario);
        var status = await Data(await Send(scenario.Exam.Student, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}"));
        Assert.True(status.GetProperty("segments").GetProperty("items")[0].GetProperty("canDeleteLocalFile").GetBoolean());
        Assert.DoesNotContain(_storageRoot, status.ToString());
        Assert.DoesNotContain("objectKey", status.ToString());
        var closed = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/complete", new { lastSequenceNumber = 1 }));
        Assert.Equal("Ready", closed.GetProperty("status").GetString());
        var replay = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/complete", new { lastSequenceNumber = 1 }));
        Assert.Equal(closed.GetProperty("revision").GetGuid(), replay.GetProperty("revision").GetGuid());
        var playback = await Data(await Send(scenario.Exam.Chief, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/playback"));
        Assert.True(playback.GetProperty("requiresAuthentication").GetBoolean());
        var content = await Send(scenario.Exam.Chief, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/content");
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal(Video(), await content.Content.ReadAsByteArrayAsync());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.True(await db.AuditLogs.AnyAsync(item => item.EntityId == scenario.RecordingId && item.Action == "AccessProctoringPlayback"));
    }

    [Fact]
    public async Task Missing_Final_Segments_Can_Upload_After_Submit_Without_Modifying_Answers()
    {
        var scenario = await Setup();
        await UploadAndComplete(scenario);
        Clock.Now = Clock.Now.AddSeconds(2);
        var closing = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/complete", new { lastSequenceNumber = 2 }), HttpStatusCode.Accepted);
        Assert.Contains(2, closing.GetProperty("missingSequenceNumbers").EnumerateArray().Select(item => item.GetInt32()));
        var submitted = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/submit",
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        Assert.Contains("Submitted", submitted.ToString());
        await UploadAndComplete(scenario, 2);
        var completed = await Data(await Send(scenario.Exam.Student, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}"));
        Assert.Equal("Ready", completed.GetProperty("status").GetString());
        var newSession = await Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/recordings", new { clientRecordingId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict, newSession.StatusCode);
        Clock.Now = Clock.Now.AddMinutes(11);
        var late = await Register(scenario, 2);
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Contains("UPLOAD_WINDOW_CLOSED", await late.Content.ReadAsStringAsync());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(ExamAttemptStatus.Submitted, (await db.ExamAttempts.SingleAsync(item => item.AttemptId == scenario.AttemptId)).Status);
    }

    [Fact]
    public async Task Ownership_Roles_And_Assigned_Invigilator_Are_Enforced()
    {
        var scenario = await Setup();
        await UploadAndComplete(scenario);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(scenario.Exam.OtherStudent, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(scenario.Exam.Student, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/playback")).StatusCode);
        AppUser unrelated;
        AppUser foreign;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var otherUniversity = await db.Universities.FirstAsync(item => item.UniversityId != scenario.Exam.Student.UniversityId);
            unrelated = new AppUser
            {
                UniversityId = scenario.Exam.Student.UniversityId,
                Role = UserRole.Lecturer,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com"
            };
            foreign = new AppUser
            {
                UniversityId = otherUniversity.UniversityId,
                Role = UserRole.Examiner,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com"
            };
            db.AddRange(unrelated, foreign);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Send(unrelated, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/playback")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(foreign, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/recordings", new
        {
            clientRecordingId = Guid.NewGuid(),
            studentId = scenario.Exam.OtherStudent.UserId
        })).StatusCode);
    }

    [Fact]
    public async Task Invalid_Video_And_Reused_Sequences_Are_Rejected_Without_Accepting_Data()
    {
        var scenario = await Setup();
        var bytes = Video(audio: true);
        await Data(await Register(scenario, 1, bytes));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(scenario.Exam.Student, HttpMethod.Put, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/content", raw: bytes)).StatusCode);
        var invalid = await Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/complete");
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        Assert.Contains("INVALID_VIDEO", await invalid.Content.ReadAsStringAsync());
        var different = await Register(scenario, 1, Video());
        Assert.Equal(HttpStatusCode.Conflict, different.StatusCode);
        Assert.Contains("SEGMENT_SEQUENCE_REUSED", await different.Content.ReadAsStringAsync());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var segment = await db.ProctoringRecordingSegments.SingleAsync(item => item.RecordingId == scenario.RecordingId);
        Assert.Equal(ProctoringSegmentStatus.Failed, segment.Status);
        Assert.Null(segment.VerifiedAt);
    }

    internal async Task RunMaintenance()
    {
        using var scope = _application.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IProctoringMaintenanceService>().RunOnceAsync(default);
    }

    [Fact]
    public async Task Maintenance_Marks_Missing_Recordings_And_Deletes_Expired_Files()
    {
        var scenario = await Setup();
        await UploadAndComplete(scenario);
        Clock.Now = Clock.Now.AddSeconds(2);
        await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/proctoring-recordings/{scenario.RecordingId}/complete", new { lastSequenceNumber = 2 }), HttpStatusCode.Accepted);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var attempt = await db.ExamAttempts.SingleAsync(item => item.AttemptId == scenario.AttemptId);
            Clock.Now = attempt.DeadlineAt.AddMinutes(11);
        }
        await RunMaintenance();
        var incomplete = await Data(await Send(scenario.Exam.Student, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}"));
        Assert.Equal("Incomplete", incomplete.GetProperty("status").GetString());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var recording = await db.ProctoringRecordings.SingleAsync(item => item.RecordingId == scenario.RecordingId);
            Clock.Now = recording.ExpiresAt.AddSeconds(1);
        }
        await RunMaintenance();
        await RunMaintenance();
        await using var verification = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(ProctoringRecordingStatus.Deleted, (await verification.ProctoringRecordings.SingleAsync(item => item.RecordingId == scenario.RecordingId)).Status);
        Assert.Empty(Directory.EnumerateFiles(_storageRoot, "*.mp4", SearchOption.AllDirectories));
        Assert.Equal(HttpStatusCode.Gone, (await Send(scenario.Exam.Chief, HttpMethod.Get, $"/proctoring-recordings/{scenario.RecordingId}/segments/1/playback")).StatusCode);
    }

    [Fact]
    public async Task Attempt_Policy_Is_Frozen_And_Consent_Retries_Use_The_Frozen_Version()
    {
        var scenario = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var exam = await db.ExamSchedules.Where(item => item.ExamScheduleId == scenario.Exam.ScheduleId)
                .Select(item => item.ExamSubject).SingleAsync();
            exam.CameraRequired = false;
            exam.RecordingRetentionDays = 90;
            await db.SaveChangesAsync();
        }
        var settings = _application.Services.GetRequiredService<IOptions<ProctoringSettings>>().Value;
        settings.Enabled = false;
        settings.PolicyVersion = "recording-policy-v2";
        settings.DefaultRetentionDays = 90;
        settings.UploadGraceSeconds = 60;
        var policy = await Data(await Send(scenario.Exam.Student, HttpMethod.Get, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/recording-policy"));
        Assert.True(policy.GetProperty("recordingRequired").GetBoolean());
        Assert.True(policy.GetProperty("enabled").GetBoolean());
        Assert.Equal(30, policy.GetProperty("retentionDays").GetInt32());
        Assert.Equal(600, policy.GetProperty("uploadGraceSeconds").GetInt32());
        Assert.Equal("recording-policy-v1", policy.GetProperty("policyVersion").GetString());
        await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/recording-consent",
            new { accepted = true, policyVersion = "recording-policy-v1" }));
        await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/recordings",
            new { clientRecordingId = Guid.NewGuid() }), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Storage_Delete_Failure_Does_Not_Pretend_Expired_Files_Were_Deleted()
    {
        var scenario = await Setup();
        await UploadAndComplete(scenario);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Clock.Now = (await db.ProctoringRecordings.SingleAsync(item => item.RecordingId == scenario.RecordingId)).ExpiresAt.AddSeconds(1);
        }
        using var scope = _application.Services.CreateScope();
        var storage = new FailingDeletionStorage(scope.ServiceProvider.GetRequiredService<IProctoringRecordingStorage>());
        var maintenance = new ProctoringMaintenanceService(scope.ServiceProvider.GetRequiredService<IProctoringMaintenanceRepository>(),
            storage, Clock, NullLogger<ProctoringMaintenanceService>.Instance);
        await maintenance.RunOnceAsync(default);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.NotEqual(ProctoringRecordingStatus.Deleted, (await db.ProctoringRecordings.SingleAsync(item => item.RecordingId == scenario.RecordingId)).Status);
        }
        storage.Fail = false;
        await maintenance.RunOnceAsync(default);
        await using var verification = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(ProctoringRecordingStatus.Deleted, (await verification.ProctoringRecordings.SingleAsync(item => item.RecordingId == scenario.RecordingId)).Status);
    }

    private sealed class FailingDeletionStorage(IProctoringRecordingStorage inner) : IProctoringRecordingStorage
    {
        public bool Fail { get; set; } = true;
        public bool IsLocal => inner.IsLocal;
        public Task<ProctoringUploadTicket> CreateUploadTicketAsync(ProctoringStoredObject target, long sizeBytes, string sha256, DateTimeOffset expiresAt, string localUploadPath, CancellationToken cancellationToken)
        {
            return inner.CreateUploadTicketAsync(target, sizeBytes, sha256, expiresAt, localUploadPath, cancellationToken);
        }
        public Task<ProctoringObjectDownload?> OpenAsync(ProctoringStoredObject source, CancellationToken cancellationToken)
        {
            return inner.OpenAsync(source, cancellationToken);
        }
        public Task<ProctoringStoredObject> PromoteAsync(ProctoringStoredObject source, string etag, string targetKey, CancellationToken cancellationToken)
        {
            return inner.PromoteAsync(source, etag, targetKey, cancellationToken);
        }
        public Task<string> GetReadUrlAsync(ProctoringStoredObject source, DateTimeOffset expiresAt, string localReadPath, CancellationToken cancellationToken)
        {
            return inner.GetReadUrlAsync(source, expiresAt, localReadPath, cancellationToken);
        }
        public Task DeleteAllVersionsAsync(ProctoringStoredObject source, CancellationToken cancellationToken)
        {
            if (Fail)
            {
                throw new LearnAble.BE.Repositories.Exceptions.FileStorageException();
            }
            return inner.DeleteAllVersionsAsync(source, cancellationToken);
        }
        public Task UploadLocalAsync(ProctoringStoredObject target, Stream input, long expectedSize, string sha256, CancellationToken cancellationToken)
        {
            return inner.UploadLocalAsync(target, input, expectedSize, sha256, cancellationToken);
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
        if (Directory.Exists(_storageRoot))
        {
            Directory.Delete(_storageRoot, true);
        }
    }
}
