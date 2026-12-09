using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamActivityApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    internal RoomOperationClock Clock { get; } = new();
    internal sealed record Scenario(ExamAttemptTests.Scenario Exam, Guid AttemptId, Guid SessionId, AppUser Examiner);

    public ExamActivityApiTests(AudioApiFactory factory) : this(factory, true, "activity-policy-v1")
    {
    }

    internal ExamActivityApiTests(AudioApiFactory factory, bool enabled, string version)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.PostConfigure<ExamActivitySettings>(settings =>
            {
                settings.Enabled = enabled;
                settings.PolicyVersion = version;
            });
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(ExamActivityMaintenanceWorker)).ToList())
            {
                services.Remove(descriptor);
            }
        }));
        _client = _application.CreateClient();
    }

    internal async Task<Scenario> Setup(bool start = true)
    {
        using var attempts = new ExamAttemptTests(_factory);
        var exam = await attempts.SetupAsync();
        AppUser examiner;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            examiner = new AppUser
            {
                UniversityId = exam.Student.UniversityId,
                Role = UserRole.Examiner,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com",
                FullName = "Activity examiner"
            };
            db.Add(examiner);
            await db.SaveChangesAsync();
        }
        if (!start)
        {
            return new(exam, Guid.Empty, Guid.Empty, examiner);
        }
        await Data(await Send(exam.Student, HttpMethod.Post, $"/me/exam-schedules/{exam.ScheduleId}/activity-consent",
            new { accepted = true, policyVersion = "activity-policy-v1" }));
        var attempt = await Data(await Send(exam.Student, HttpMethod.Post, $"/me/exam-schedules/{exam.ScheduleId}/attempt"), HttpStatusCode.Created);
        var attemptId = attempt.GetProperty("attemptId").GetGuid();
        var session = await Data(await Send(exam.Student, HttpMethod.Post, $"/exam-attempts/{attemptId}/activity-sessions",
            new { clientSessionId = Guid.NewGuid(), clientStartedAt = Clock.Now, schemaVersion = 1 }));
        return new(exam, attemptId, session.GetProperty("sessionId").GetGuid(), examiner);
    }

    internal async Task<HttpResponseMessage> Send(AppUser actor, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests" }));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(actor.UserId,
            actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return await _client.SendAsync(request);
    }

    internal static async Task<JsonElement> Data(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, received {response.StatusCode}: {text}");
        using var json = JsonDocument.Parse(text);
        return json.RootElement.GetProperty("data").Clone();
    }

    internal static object Event(long sequence = 1, Guid? eventId = null, string type = "EXAM_WINDOW_FOCUS_LOST",
        object? metadata = null, long elapsed = 0, DateTimeOffset? occurredAt = null)
    {
        return new
        {
            clientEventId = eventId ?? Guid.NewGuid(),
            sequenceNumber = sequence,
            eventType = type,
            occurredAt = occurredAt ?? new DateTimeOffset(2030, 10, 24, 2, 5, 0, TimeSpan.Zero),
            clientElapsedMs = elapsed,
            metadata = metadata ?? new { }
        };
    }

    internal Task<HttpResponseMessage> Batch(Scenario scenario, params object[] events)
    {
        return Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/activities/batch",
            new { sessionId = scenario.SessionId, events });
    }

    [Fact]
    public async Task Consent_Is_Separate_Required_And_Frozen_At_Attempt_Start()
    {
        var scenario = await Setup(start: false);
        var policy = await Data(await Send(scenario.Exam.Student, HttpMethod.Get, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/activity-policy"));
        Assert.True(policy.GetProperty("enabled").GetBoolean());
        var eventTypes = policy.GetProperty("eventTypes").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Equal(ExamActivityEventCodes.All.Count, eventTypes.Length);
        Assert.Contains("PERSON_NOT_DETECTED", eventTypes);
        Assert.Contains("PERSON_DETECTED", eventTypes);
        Assert.Contains("MULTIPLE_PERSONS_DETECTED", eventTypes);
        Assert.Contains("MULTIPLE_PERSONS_CLEARED", eventTypes);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(scenario.Exam.Student, HttpMethod.Post,
            $"/me/exam-schedules/{scenario.Exam.ScheduleId}/attempt")).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamAttempts.AnyAsync(attempt => attempt.EnrollmentId == scenario.Exam.EnrollmentId));
        var consent = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/activity-consent",
            new { accepted = true, policyVersion = "activity-policy-v1" }));
        await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/attempt"), HttpStatusCode.Created);
        var retry = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/activity-consent",
            new { accepted = true, policyVersion = "activity-policy-v1" }));
        Assert.Equal(consent.GetProperty("consentAt").GetDateTimeOffset(), retry.GetProperty("consentAt").GetDateTimeOffset());
        var attempt = await db.ExamAttempts.SingleAsync(attempt => attempt.EnrollmentId == scenario.Exam.EnrollmentId);
        Assert.True(attempt.ActivityLoggingEnabled);
        Assert.Equal(30, attempt.ActivityRetentionDays);
        Assert.Equal(600, attempt.ActivityUploadGraceSeconds);
        var enrollment = await db.ExamEnrollments.SingleAsync(item => item.EnrollmentId == scenario.Exam.EnrollmentId);
        Assert.Null(enrollment.RecordingConsentAt);
    }

    [Fact]
    public async Task Batches_Are_Idempotent_Conflict_Atomic_And_Expose_Missing_Ranges()
    {
        var scenario = await Setup();
        var first = Event(1);
        var thirdId = Guid.NewGuid();
        var third = Event(3, thirdId);
        var accepted = await Data(await Batch(scenario, first, third));
        Assert.Equal(2, accepted.GetProperty("acceptedEventIds").GetArrayLength());
        var retry = await Data(await Batch(scenario, first, third));
        Assert.Equal(0, retry.GetProperty("acceptedEventIds").GetArrayLength());
        Assert.Equal(2, retry.GetProperty("duplicateEventIds").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await Batch(scenario, Event(2), Event(3, thirdId, "EXAM_WINDOW_FOCUS_GAINED"))).StatusCode);
        var summary = await Data(await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities/summary"));
        Assert.Equal(2, summary.GetProperty("totalCount").GetInt32());
        var gap = Assert.Single(summary.GetProperty("sessions")[0].GetProperty("missingRanges").EnumerateArray());
        Assert.Equal(2, gap.GetProperty("from").GetInt64());
        Assert.Equal(2, gap.GetProperty("to").GetInt64());
        Assert.False(summary.GetProperty("missingTailDetectable").GetBoolean());
        var page = await Data(await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities?pageSize=1&eventType=EXAM_WINDOW_FOCUS_LOST"));
        Assert.Equal(2, page.GetProperty("events").GetProperty("totalCount").GetInt32());
        Assert.Single(page.GetProperty("events").GetProperty("items").EnumerateArray());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.True(await db.AuditLogs.AnyAsync(audit => audit.EntityId == scenario.AttemptId && audit.Action == "ViewExamActivities"));
    }

    [Theory]
    [InlineData("KEY_DOWN", "{}")]
    [InlineData("0", "{}")]
    [InlineData("COPY_ATTEMPTED", "{\"outcome\":\"Blocked\",\"text\":\"secret\"}")]
    [InlineData("KEY_SHORTCUT_USED", "{\"shortcut\":\"CTRL_C\",\"outcome\":\"Observed\",\"keyCode\":65}")]
    [InlineData("FOREGROUND_APP_CHANGED", "{\"processName\":\"/private/secret.exe\"}")]
    [InlineData("EXAM_WINDOW_FOCUS_LOST", "{\"windowTitle\":\"secret\"}")]
    [InlineData("CAMERA_UNAVAILABLE", "{}")]
    [InlineData("ANSWER_CHANGED", "{}")]
    [InlineData("EXAM_WINDOW_FOCUS_LOST", "[]")]
    [InlineData("EXAM_WINDOW_FOCUS_LOST", "null")]
    public async Task Invalid_Events_Reject_The_Whole_Batch(string type, string metadata)
    {
        var scenario = await Setup();
        using var document = JsonDocument.Parse(metadata);
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario, Event(), Event(2, type: type, metadata: document.RootElement.Clone()))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamActivityLogs.AnyAsync(activity => activity.AttemptId == scenario.AttemptId));
    }

    [Fact]
    public async Task Metadata_Is_Canonical_And_Question_Must_Belong_To_Frozen_Attempt()
    {
        var scenario = await Setup();
        var id = Guid.NewGuid();
        await Data(await Batch(scenario, Event(eventId: id, type: "KEY_SHORTCUT_USED", metadata: new { shortcut = "CTRL_C", outcome = "Blocked" })));
        var retry = await Data(await Batch(scenario, Event(eventId: id, type: "KEY_SHORTCUT_USED", metadata: new { outcome = "Blocked", shortcut = "CTRL_C" })));
        Assert.Single(retry.GetProperty("duplicateEventIds").EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario, Event(2, type: "QUESTION_OPENED", metadata: new { attemptQuestionId = Guid.NewGuid() }))).StatusCode);
        await Data(await Batch(scenario, Event(2, type: "ANSWER_CHANGED", metadata: new { attemptQuestionId = scenario.Exam.Paper.SingleId, answerOperationId = Guid.NewGuid() })));
    }

    [Fact]
    public async Task Only_Owner_Can_Write_And_Only_Authorized_Exam_Personnel_Can_Read()
    {
        var scenario = await Setup();
        AppUser foreign;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            foreign = new AppUser
            {
                UniversityId = await db.Universities.Where(item => item.UniversityId != scenario.Exam.Student.UniversityId)
                .Select(item => item.UniversityId).FirstAsync(),
                Role = UserRole.Examiner,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com"
            };
            db.Add(foreign);
            await db.SaveChangesAsync();
        }
        var path = $"/exam-attempts/{scenario.AttemptId}/activities";
        Assert.Equal(HttpStatusCode.NotFound, (await Send(scenario.Exam.OtherStudent, HttpMethod.Post, path + "/batch", new { sessionId = scenario.SessionId, events = new[] { Event() } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(scenario.Exam.Student, HttpMethod.Get, path)).StatusCode);
        await Data(await Send(scenario.Exam.Chief, HttpMethod.Get, path));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(foreign, HttpMethod.Get, path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(foreign, HttpMethod.Get, path + "/summary")).StatusCode);
        await Data(await Send(scenario.Examiner, HttpMethod.Get, path));
    }

    [Fact]
    public async Task Session_Retries_And_Client_Clock_Uncertainty_Are_Explicit()
    {
        var scenario = await Setup();
        var clientSessionId = Guid.NewGuid();
        var body = new { clientSessionId, clientStartedAt = Clock.Now.AddDays(-1), schemaVersion = 1 };
        var path = $"/exam-attempts/{scenario.AttemptId}/activity-sessions";
        var session = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, path, body));
        Assert.Equal("Unknown", session.GetProperty("timeBasis").GetString());
        var retry = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, path, body));
        Assert.Equal(session.GetProperty("sessionId").GetGuid(), retry.GetProperty("sessionId").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(scenario.Exam.Student, HttpMethod.Post, path, new { clientSessionId, clientStartedAt = Clock.Now, schemaVersion = 1 })).StatusCode);
        var unknown = scenario with { SessionId = session.GetProperty("sessionId").GetGuid() };
        await Data(await Batch(unknown, Event()));
        var page = await Data(await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities"));
        var item = page.GetProperty("events").GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, item.GetProperty("attemptOffsetMs").ValueKind);
        Assert.Equal("Unsynchronized", item.GetProperty("video").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario, Event(2, elapsed: 1000000))).StatusCode);
    }

    [Fact]
    public async Task Offline_Backlog_Is_Accepted_During_Grace_But_New_Capture_And_Late_Uploads_Are_Rejected()
    {
        var scenario = await Setup();
        var before = Clock.Now;
        Clock.Now = before.AddSeconds(10);
        await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/submit",
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        Clock.Now = before.AddSeconds(30);
        var offline = await Data(await Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/activity-sessions",
            new { clientSessionId = Guid.NewGuid(), clientStartedAt = before, schemaVersion = 1 }));
        Assert.Equal("ClientReported", offline.GetProperty("timeBasis").GetString());
        var resumed = scenario with { SessionId = offline.GetProperty("sessionId").GetGuid() };
        var backlog = Event(elapsed: 5000, occurredAt: before.AddSeconds(5));
        await Data(await Batch(resumed, backlog));
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(resumed, Event(2, elapsed: 20000, occurredAt: before.AddSeconds(20)))).StatusCode);
        Clock.Now = before.AddSeconds(611);
        var retry = await Data(await Batch(resumed, backlog));
        Assert.Single(retry.GetProperty("duplicateEventIds").EnumerateArray());
        Assert.Equal(HttpStatusCode.Conflict, (await Batch(resumed, Event(2, elapsed: 6000, occurredAt: before.AddSeconds(6)))).StatusCode);
    }

    [Fact]
    public async Task Retention_Deletes_Events_And_Sessions_And_Access_Expires()
    {
        var scenario = await Setup();
        await Data(await Batch(scenario, Event()));
        Clock.Now = Clock.Now.AddDays(31);
        Assert.Equal(HttpStatusCode.Gone, (await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities")).StatusCode);
        using var retention = new ExamActivityMaintenanceRepository(_factory.DatabaseOptions);
        Assert.True(await retention.DeleteExpiredAsync(Clock.Now, default) >= 1);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamActivityLogs.AnyAsync(activity => activity.AttemptId == scenario.AttemptId));
        Assert.False(await db.ExamActivitySessions.AnyAsync(session => session.AttemptId == scenario.AttemptId));
        Assert.True(await db.ExamAttempts.AnyAsync(attempt => attempt.AttemptId == scenario.AttemptId));
    }

    [Fact]
    public async Task Frozen_Attempts_Continue_When_Config_Changes_And_Legacy_Attempts_Remain_Disabled()
    {
        var scenario = await Setup();
        using var disabled = new ExamActivityApiTests(_factory, false, "activity-policy-v2");
        var policy = await Data(await disabled.Send(scenario.Exam.Student, HttpMethod.Get, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/activity-policy"));
        Assert.True(policy.GetProperty("enabled").GetBoolean());
        Assert.Equal("activity-policy-v1", policy.GetProperty("policyVersion").GetString());
        await Data(await disabled.Batch(scenario, Event()));
        await Data(await disabled.Send(scenario.Exam.Student, HttpMethod.Post, $"/me/exam-schedules/{scenario.Exam.ScheduleId}/activity-consent",
            new { accepted = true, policyVersion = "activity-policy-v1" }));
        var legacy = await Setup(start: false);
        var attempt = await Data(await disabled.Send(legacy.Exam.Student, HttpMethod.Post,
            $"/me/exam-schedules/{legacy.Exam.ScheduleId}/attempt"), HttpStatusCode.Created);
        var legacyPolicy = await Data(await Send(legacy.Exam.Student, HttpMethod.Get, $"/me/exam-schedules/{legacy.Exam.ScheduleId}/activity-policy"));
        Assert.False(legacyPolicy.GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(legacy.Exam.Student, HttpMethod.Post,
            $"/exam-attempts/{attempt.GetProperty("attemptId").GetGuid()}/activity-sessions",
            new { clientSessionId = Guid.NewGuid(), clientStartedAt = Clock.Now, schemaVersion = 1 })).StatusCode);
    }

    [Fact]
    public async Task Invalid_Batch_Sizes_Unknown_Fields_And_Repeated_Identifiers_Are_Rejected()
    {
        var scenario = await Setup();
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario, Enumerable.Range(1, 101).Select(number => Event(number)).ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario, Event(), Event())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario.Exam.Student, HttpMethod.Post,
            $"/exam-attempts/{scenario.AttemptId}/activities/batch", new { sessionId = scenario.SessionId, events = new object[] { Event() }, userId = scenario.Exam.Student.UserId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario.Exam.Student, HttpMethod.Post,
            $"/exam-attempts/{scenario.AttemptId}/activities/batch", new { sessionId = scenario.SessionId, events = new object?[] { null } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Batch(scenario, Event(type: "FOREGROUND_APP_CHANGED", metadata: new { processName = new string('x', 2049) }))).StatusCode);
    }

    [Fact]
    public async Task Viewer_Returns_Approximate_Video_References_And_Explicit_Unavailable_States()
    {
        var scenario = await Setup();
        var start = Clock.Now;
        Guid recordingId;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var recording = new ProctoringRecording
            {
                AttemptId = scenario.AttemptId,
                UniversityId = scenario.Exam.Student.UniversityId!.Value,
                ClientRecordingId = Guid.NewGuid(),
                StartedAt = start.AddSeconds(3),
                ExpiresAt = start.AddDays(30),
                StorageBucket = "test-only",
                StoragePrefix = "proctoring"
            };
            var expired = new ProctoringRecording
            {
                AttemptId = scenario.AttemptId,
                UniversityId = scenario.Exam.Student.UniversityId!.Value,
                ClientRecordingId = Guid.NewGuid(),
                StartedAt = start,
                ExpiresAt = start.AddSeconds(55),
                StorageBucket = "test-only",
                StoragePrefix = "proctoring"
            };
            recordingId = recording.RecordingId;
            db.AddRange(recording, expired);
            ProctoringRecordingSegment Segment(ProctoringRecording parent, int sequence, long offset, bool ready) => new()
            {
                RecordingId = parent.RecordingId,
                SequenceNumber = sequence,
                StartedOffsetMs = offset,
                DurationMs = 10000,
                Status = ready ? ProctoringSegmentStatus.Ready : ProctoringSegmentStatus.PendingUpload,
                ExpectedSizeBytes = 100,
                VerifiedSizeBytes = ready ? 100 : null,
                VerifiedDurationMs = ready ? 10000 : null,
                VerifiedAt = ready ? start : null,
                ChecksumSha256 = new string('a', 64),
                ObjectKey = Guid.NewGuid().ToString("N"),
                UploadObjectKey = Guid.NewGuid().ToString("N"),
                CreatedAt = start,
                UploadUrlExpiresAt = start.AddMinutes(5)
            };
            db.AddRange(Segment(recording, 1, 4000, true), Segment(recording, 2, 17000, false), Segment(expired, 1, 40000, true));
            await db.SaveChangesAsync();
        }
        Clock.Now = start.AddSeconds(60);
        await Data(await Batch(scenario, Event(1, elapsed: 10000, occurredAt: start.AddSeconds(10)),
            Event(2, elapsed: 25000, occurredAt: start.AddSeconds(25)), Event(3, elapsed: 45000, occurredAt: start.AddSeconds(45)),
            Event(4, elapsed: 58000, occurredAt: start.AddSeconds(58))));
        var page = await Data(await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities"));
        var events = page.GetProperty("events").GetProperty("items");
        Assert.Equal("Available", events[0].GetProperty("video").GetProperty("status").GetString());
        Assert.Equal(recordingId, events[0].GetProperty("video").GetProperty("recordingId").GetGuid());
        Assert.Equal(3000, events[0].GetProperty("video").GetProperty("seekOffsetMs").GetInt64());
        Assert.Equal("Approximate", events[0].GetProperty("video").GetProperty("syncQuality").GetString());
        Assert.Equal("NotReady", events[1].GetProperty("video").GetProperty("status").GetString());
        Assert.Equal("Expired", events[2].GetProperty("video").GetProperty("status").GetString());
        Assert.Equal("NoVideo", events[3].GetProperty("video").GetProperty("status").GetString());
        Assert.DoesNotContain("test-only", page.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_Published_Event_Type_Is_Accepted_With_Its_Allowed_Metadata()
    {
        var scenario = await Setup();
        object Metadata(ExamActivityEventType type)
        {
            return type switch
            {
                ExamActivityEventType.QuestionOpened or ExamActivityEventType.AnswerChanged => new { attemptQuestionId = scenario.Exam.Paper.SingleId },
                ExamActivityEventType.KeyShortcutUsed => new { shortcut = "ALT_TAB", outcome = "Observed" },
                ExamActivityEventType.CopyAttempted or ExamActivityEventType.PasteAttempted or ExamActivityEventType.CutAttempted => new { outcome = "Blocked" },
                ExamActivityEventType.ForegroundAppChanged or ExamActivityEventType.MonitoredAppStarted or ExamActivityEventType.MonitoredAppStopped => new { processName = "example.exe", platform = "Windows" },
                ExamActivityEventType.CameraUnavailable or ExamActivityEventType.RecordingInterrupted => new { reasonCode = "Unknown" },
                _ => new { }
            };
        }
        var events = Enum.GetValues<ExamActivityEventType>().Select((type, index) => Event(index + 1, type: type.ToCode(), metadata: Metadata(type))).ToArray();
        var result = await Data(await Batch(scenario, events));
        Assert.Equal(events.Length, result.GetProperty("acceptedEventIds").GetArrayLength());
    }

    [Fact]
    public async Task Huge_Sequence_Gaps_Are_Bounded_Ranges_And_Clock_Jumps_Are_Unsynchronized()
    {
        var scenario = await Setup();
        await Data(await Batch(scenario, Event(1000000000, occurredAt: Clock.Now.AddHours(3))));
        var summary = await Data(await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities/summary"));
        var range = Assert.Single(summary.GetProperty("sessions")[0].GetProperty("missingRanges").EnumerateArray());
        Assert.Equal(1, range.GetProperty("from").GetInt64());
        Assert.Equal(999999999, range.GetProperty("to").GetInt64());
        var page = await Data(await Send(scenario.Examiner, HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities"));
        Assert.Equal("Unknown", page.GetProperty("events").GetProperty("items")[0].GetProperty("timeBasis").GetString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
    }
}
