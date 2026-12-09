using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

// End-to-end HTTP tests using the real attempt status reader (no fake), so entry-status
// and check-out observe persisted attempt state.
public sealed partial class ExamAttemptTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _baseFactory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly RoomOperationClock _clock = new();

    internal sealed record Scenario(AppUser Chief, AppUser Student, AppUser OtherStudent, Guid ScheduleId, Guid EnrollmentId,
        ExamAttemptTestData.Paper Paper, Guid ForeignPaperId, Guid DraftPaperId, DateTimeOffset Start);

    public ExamAttemptTests(AudioApiFactory factory)
    {
        _baseFactory = factory;
        _application = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));
        _client = _application.CreateClient();
    }

    internal async Task<Scenario> SetupAsync(bool checkIn = true, bool open = true)
    {
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var profile = await db.StudentProfiles.Include(x => x.AppUser).FirstAsync(x => x.AppUser.Status == UserStatus.Active && x.EnrollmentStatus == EnrollmentStatus.Studying);
        var student = profile.AppUser;
        var university = student.UniversityId!.Value;
        AppUser User(UserRole role) => new() { UniversityId = university, Role = role, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = role.ToString() };
        var chief = User(UserRole.Lecturer);
        var otherStudent = User(UserRole.Student);
        var subject = await db.Subjects.FirstAsync(x => x.UniversityId == university);
        var otherSubject = await db.Subjects.FirstAsync(x => x.UniversityId == university && x.SubjectId != subject.SubjectId);
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == university);
        var type = new ExamType { UniversityId = university, Code = Guid.NewGuid().ToString("N"), Name = "Attempt tests" };
        ExamSubject Exam(Guid subjectId) => new() { SubjectId = subjectId, ExamTypeId = type.ExamTypeId, SemesterId = semester.SemesterId,
            CreatedBy = chief.UserId, Status = ExamSubjectStatus.Ready, DurationMinutes = 60, Name = "Attempt exam", ShuffleQuestions = true, ShuffleOptions = true };
        var exam = Exam(subject.SubjectId);
        var foreignExam = Exam(otherSubject.SubjectId);
        var room = new ExamRoom { UniversityId = university, RoomCode = Guid.NewGuid().ToString("N"), Name = "Attempt room" };
        var start = _clock.Now.AddMinutes(-5);
        var shift = new ExamShift { ExamRoomId = room.ExamRoomId, StartsAt = start, EndsAt = start.AddHours(2), Name = "Morning" };
        var schedule = new ExamSchedule { ExamSubjectId = exam.ExamSubjectId, ExamShiftId = shift.ExamShiftId,
            EntryOpensAt = start, EntryClosesAt = start.AddMinutes(30), Status = ExamScheduleStatus.Published };
        var enrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = student.UserId };
        var otherEnrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = otherStudent.UserId };
        db.AddRange(chief, otherStudent, type, exam, foreignExam, room, shift, schedule, enrollment, otherEnrollment);
        db.Add(new LecturerProfile { UserId = chief.UserId });
        db.Add(new StudentProfile { UserId = otherStudent.UserId, MajorId = profile.MajorId, CurriculumId = profile.CurriculumId });
        db.Add(new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId, LecturerId = chief.UserId, AssignmentRole = InvigilatorRole.Chief });
        for (var column = 1; column <= 2; column++)
        {
            var seat = new RoomSeat { ExamRoomId = room.ExamRoomId, SeatCode = $"A{column}", RowNumber = 1, ColumnNumber = column, HasComputer = true };
            db.Add(seat);
            db.Add(new StudentExamSheet { EnrollmentId = column == 1 ? enrollment.EnrollmentId : otherEnrollment.EnrollmentId, SeatId = seat.SeatId });
        }
        var paper = ExamAttemptTestData.AddPublishedPaper(db, exam, type, chief);
        var foreignPaper = ExamAttemptTestData.AddPublishedPaper(db, foreignExam, type, chief);
        var draftPaper = ExamAttemptTestData.AddPublishedPaper(db, exam, type, chief, ExamPaperStatus.Draft);
        await db.SaveChangesAsync();
        var scenario = new Scenario(chief, student, otherStudent, schedule.ExamScheduleId, enrollment.EnrollmentId, paper, foreignPaper.PaperId, draftPaper.PaperId, start);
        if (checkIn)
        {
            await DataAsync(await SendAsync(HttpMethod.Put, $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{scenario.EnrollmentId}/check-in", chief));
        }

        if (open)
        {
            await DataAsync(await OpenAsync(scenario, new { examPaperId = paper.PaperId }));
        }

        return scenario;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser? user, object? body = null, string? etag = null)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }
        if (body is not null) request.Content = body as HttpContent ?? JsonContent.Create(body);
        if (user is not null)
        {
            var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
                Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
                .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return await _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> OpenAsync(Scenario scenario, object? body) =>
        SendAsync(HttpMethod.Post, $"/lecturer/exam-schedules/{scenario.ScheduleId}/open", scenario.Chief, body);

    internal Task<HttpResponseMessage> StartAsync(Scenario scenario, AppUser? user = null) =>
        SendAsync(HttpMethod.Post, $"/me/exam-schedules/{scenario.ScheduleId}/attempt", user ?? scenario.Student);

    private Task<HttpResponseMessage> SaveAsync(Scenario scenario, Guid attemptId, Guid questionId, object body) =>
        SendAsync(HttpMethod.Put, $"/exam-attempts/{attemptId}/answers/{questionId}", scenario.Student, body);

    private Task<HttpResponseMessage> SubmitAsync(Scenario scenario, Guid attemptId, object body) =>
        SendAsync(HttpMethod.Post, $"/exam-attempts/{attemptId}/submit", scenario.Student, body);

    private static object Single(Guid operationId, long baseRevision, params Guid[] options) =>
        new { operationId, baseRevision, revision = baseRevision + 1, answer = new { kind = "Single", selectedOptionIds = options } };

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{response.StatusCode}: {body}");
        var root = JsonDocument.Parse(body).RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("data").ValueKind);
        return root.GetProperty("errors")[0].GetString()!;
    }

    private async Task<Guid> StartedAttemptAsync(Scenario scenario) =>
        (await DataAsync(await StartAsync(scenario), HttpStatusCode.Created)).GetProperty("attemptId").GetGuid();

    [Fact]
    public async Task Start_CreatesOneAttempt_WithFrozenSafePaper_AndRetriesReturnTheSameAttempt()
    {
        var scenario = await SetupAsync();
        var ready = await DataAsync(await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/entry-status", scenario.Student));
        Assert.Equal("ReadyToStart", ready.GetProperty("state").GetString());

        var created = await StartAsync(scenario);
        var rawBody = await created.Content.ReadAsStringAsync();
        var session = await DataAsync(created, HttpStatusCode.Created);
        var attemptId = session.GetProperty("attemptId").GetGuid();
        Assert.EndsWith($"/api/v1/exam-attempts/{attemptId}", created.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Active", session.GetProperty("status").GetString());
        Assert.Equal(scenario.Paper.PaperId, session.GetProperty("examPaperId").GetGuid());
        Assert.Equal(_clock.Now.AddMinutes(60), session.GetProperty("deadlineAt").GetDateTimeOffset());
        Assert.Equal(3600, session.GetProperty("remainingSeconds").GetInt64());
        var questions = session.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(3, questions.Count);
        Assert.Equal(new[] { 1, 2, 3 }, questions.Select(x => x.GetProperty("position").GetInt32()));
        var single = questions.Single(x => x.GetProperty("attemptQuestionId").GetGuid() == scenario.Paper.SingleId);
        Assert.Equal(new[] { "A", "B", "C" }, single.GetProperty("options").EnumerateArray().Select(x => x.GetProperty("label").GetString()));
        Assert.StartsWith("https://", single.GetProperty("audio").GetProperty("url").GetString(), StringComparison.Ordinal);
        Assert.Empty(questions.Single(x => x.GetProperty("questionType").GetString() == "Essay").GetProperty("options").EnumerateArray());
        foreach (var secret in new[] { "isCorrect", "referenceAnswer", "gradingCriteria", "bucket", "objectKey",
                     ExamAttemptTestData.ReferenceAnswerSecret, ExamAttemptTestData.GradingCriteriaSecret, "exam-private-bucket" })
        {
            Assert.DoesNotContain(secret, rawBody, StringComparison.OrdinalIgnoreCase);
        }

        _clock.Now = _clock.Now.AddMinutes(40);
        var again = await DataAsync(await StartAsync(scenario));
        Assert.Equal(attemptId, again.GetProperty("attemptId").GetGuid());
        Assert.Equal(session.GetProperty("deadlineAt").GetString(), again.GetProperty("deadlineAt").GetString());
        Assert.Equal(
            questions.Select(x => x.GetProperty("attemptQuestionId").GetGuid()),
            again.GetProperty("questions").EnumerateArray().Select(x => x.GetProperty("attemptQuestionId").GetGuid()));
        var bySchedule = await DataAsync(await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/attempt", scenario.Student));
        Assert.Equal(attemptId, bySchedule.GetProperty("attemptId").GetGuid());
        var entry = await DataAsync(await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/entry-status", scenario.Student));
        Assert.Equal("InProgress", entry.GetProperty("state").GetString());
        Assert.Equal(attemptId, entry.GetProperty("attemptId").GetGuid());

        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Equal(1, await db.ExamAttempts.CountAsync(x => x.EnrollmentId == scenario.EnrollmentId));
        Assert.Equal(3, await db.AttemptQuestionSnapshots.CountAsync(x => x.AttemptId == attemptId));
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "StartExamAttempt" && x.EntityId == attemptId).ToListAsync());
    }

    [Fact]
    public async Task Start_RequiresCheckInAndOpenRoom_AndRecoveryNeverCreatesAnAttempt()
    {
        var scenario = await SetupAsync(checkIn: false, open: false);
        Assert.Equal("EXAM_NOT_OPEN", await ErrorAsync(await StartAsync(scenario), HttpStatusCode.Conflict));
        await DataAsync(await OpenAsync(scenario, new { examPaperId = scenario.Paper.PaperId }));
        Assert.Equal("CHECK_IN_REQUIRED", await ErrorAsync(await StartAsync(scenario), HttpStatusCode.Conflict));
        Assert.Equal("ATTEMPT_NOT_STARTED", await ErrorAsync(
            await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/attempt", scenario.Student), HttpStatusCode.NotFound));
        Assert.Equal("CHECK_IN_LOCKED", await ErrorAsync(await SendAsync(HttpMethod.Put,
            $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{scenario.EnrollmentId}/check-in", scenario.Chief), HttpStatusCode.Conflict));
        var checkedInScenario = await SetupAsync(checkIn: true, open: true);
        _clock.Now = checkedInScenario.Start.AddMinutes(30);
        Assert.Equal("ENTRY_WINDOW_CLOSED", await ErrorAsync(await StartAsync(checkedInScenario), HttpStatusCode.Conflict));
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.False(await db.ExamAttempts.AnyAsync(x => x.EnrollmentId == scenario.EnrollmentId));
        Assert.False(await db.ExamAttempts.AnyAsync(x => x.EnrollmentId == checkedInScenario.EnrollmentId));
    }

    [Fact]
    public async Task Open_RequiresSameSubjectPublishedPaper_AndNeverReplacesThePinnedPaper()
    {
        var scenario = await SetupAsync(open: false);
        Assert.Equal("PAPER_SELECTION_REQUIRED", await ErrorAsync(await OpenAsync(scenario, null), HttpStatusCode.Conflict));
        Assert.Equal("PAPER_UNAVAILABLE", await ErrorAsync(await OpenAsync(scenario, new { examPaperId = scenario.ForeignPaperId }), HttpStatusCode.Conflict));
        Assert.Equal("PAPER_UNAVAILABLE", await ErrorAsync(await OpenAsync(scenario, new { examPaperId = scenario.DraftPaperId }), HttpStatusCode.Conflict));
        Assert.Equal("VALIDATION_FAILED", await ErrorAsync(await OpenAsync(scenario, new { examPaperId = scenario.Paper.PaperId, openedBy = Guid.NewGuid() }), HttpStatusCode.BadRequest));
        var opened = await DataAsync(await OpenAsync(scenario, new { examPaperId = scenario.Paper.PaperId }));
        Assert.Equal(scenario.Paper.PaperId, opened.GetProperty("examPaperId").GetGuid());
        _clock.Now = _clock.Now.AddMinutes(1);
        var retry = await DataAsync(await OpenAsync(scenario, null));
        Assert.Equal(opened.GetProperty("openedAt").GetString(), retry.GetProperty("openedAt").GetString());
        Assert.Equal(scenario.Paper.PaperId, retry.GetProperty("examPaperId").GetGuid());
        Assert.Equal("PAPER_SELECTION_CONFLICT", await ErrorAsync(await OpenAsync(scenario, new { examPaperId = scenario.DraftPaperId }), HttpStatusCode.Conflict));
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Equal(scenario.Paper.PaperId, (await db.ExamSchedules.SingleAsync(x => x.ExamScheduleId == scenario.ScheduleId)).ExamPaperId);
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "OpenExamRoom" && x.EntityId == scenario.ScheduleId).ToListAsync());
    }

    [Fact]
    public async Task SaveAnswer_UsesRevisions_IsIdempotent_AndRejectsReuseAndInvalidAnswers()
    {
        var scenario = await SetupAsync();
        var attemptId = await StartedAttemptAsync(scenario);
        var paper = scenario.Paper;
        var operationId = Guid.NewGuid();
        var first = await DataAsync(await SaveAsync(scenario, attemptId, paper.SingleId, Single(operationId, 0, paper.SingleOptions[1])));
        Assert.Equal(1, first.GetProperty("acceptedRevision").GetInt64());
        _clock.Now = _clock.Now.AddSeconds(30);
        var retry = await DataAsync(await SaveAsync(scenario, attemptId, paper.SingleId, Single(operationId, 0, paper.SingleOptions[1])));
        Assert.Equal(1, retry.GetProperty("acceptedRevision").GetInt64());
        Assert.Equal(first.GetProperty("serverSavedAt").GetString(), retry.GetProperty("serverSavedAt").GetString());
        Assert.NotEqual(first.GetProperty("serverNow").GetString(), retry.GetProperty("serverNow").GetString());

        Assert.Equal("OPERATION_ID_REUSED", await ErrorAsync(
            await SaveAsync(scenario, attemptId, paper.SingleId, Single(operationId, 0, paper.SingleOptions[0])), HttpStatusCode.Conflict));
        Assert.Equal("ANSWER_REVISION_CONFLICT", await ErrorAsync(
            await SaveAsync(scenario, attemptId, paper.SingleId, Single(Guid.NewGuid(), 0, paper.SingleOptions[0])), HttpStatusCode.Conflict));
        Assert.Equal("INVALID_ANSWER", await ErrorAsync(
            await SaveAsync(scenario, attemptId, paper.SingleId, Single(Guid.NewGuid(), 1, paper.MultipleOptions[0])), HttpStatusCode.BadRequest));
        Assert.Equal("INVALID_ANSWER", await ErrorAsync(await SaveAsync(scenario, attemptId, paper.SingleId,
            new { operationId = Guid.NewGuid(), baseRevision = 1, revision = 2, answer = new { kind = "Essay", text = "wrong kind" } }), HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(scenario, attemptId, paper.MultipleId, new { operationId = Guid.NewGuid(), baseRevision = 0, revision = 1,
            answer = new { kind = "Multiple", selectedOptionIds = new[] { paper.MultipleOptions[0], paper.MultipleOptions[0] } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(scenario, attemptId, paper.SingleId, new { operationId = Guid.NewGuid(), baseRevision = 1, revision = 3,
            answer = new { kind = "Single", selectedOptionIds = Array.Empty<Guid>() } })).StatusCode);
        Assert.Equal("VALIDATION_FAILED", await ErrorAsync(await SaveAsync(scenario, attemptId, paper.SingleId, new { operationId = Guid.NewGuid(), baseRevision = 1, revision = 2,
            status = "Submitted", answer = new { kind = "Single", selectedOptionIds = Array.Empty<Guid>() } }), HttpStatusCode.BadRequest));
        Assert.Equal("RESOURCE_NOT_FOUND", await ErrorAsync(
            await SaveAsync(scenario, attemptId, Guid.NewGuid(), Single(Guid.NewGuid(), 0)), HttpStatusCode.NotFound));

        var essay = await DataAsync(await SaveAsync(scenario, attemptId, paper.EssayId,
            new { operationId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "  Exact text \n kept  " } }));
        Assert.Equal(1, essay.GetProperty("acceptedRevision").GetInt64());
        var cleared = await DataAsync(await SaveAsync(scenario, attemptId, paper.SingleId, Single(Guid.NewGuid(), 1)));
        Assert.Equal(2, cleared.GetProperty("acceptedRevision").GetInt64());

        var recovered = await DataAsync(await SendAsync(HttpMethod.Get, $"/exam-attempts/{attemptId}", scenario.Student));
        var answers = recovered.GetProperty("answers").EnumerateArray().ToDictionary(x => x.GetProperty("attemptQuestionId").GetGuid());
        Assert.Equal(2, answers[paper.SingleId].GetProperty("revision").GetInt64());
        Assert.Empty(answers[paper.SingleId].GetProperty("answer").GetProperty("selectedOptionIds").EnumerateArray());
        Assert.Equal("  Exact text \n kept  ", answers[paper.EssayId].GetProperty("answer").GetProperty("text").GetString());
    }

    [Fact]
    public async Task Submit_IsAtomic_ReturnsStableReceipt_AndBlocksLaterWrites()
    {
        var scenario = await SetupAsync();
        var attemptId = await StartedAttemptAsync(scenario);
        var paper = scenario.Paper;
        var saveId = Guid.NewGuid();
        await DataAsync(await SaveAsync(scenario, attemptId, paper.SingleId, Single(saveId, 0, paper.SingleOptions[0])));

        var conflicting = new
        {
            operationId = Guid.NewGuid(),
            finalAnswers = new object[]
            {
                new { operationId = Guid.NewGuid(), attemptQuestionId = paper.EssayId, baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "valid" } },
                new { operationId = Guid.NewGuid(), attemptQuestionId = paper.SingleId, baseRevision = 0, revision = 1, answer = new { kind = "Single", selectedOptionIds = Array.Empty<Guid>() } }
            }
        };
        Assert.Equal("ANSWER_REVISION_CONFLICT", await ErrorAsync(await SubmitAsync(scenario, attemptId, conflicting), HttpStatusCode.Conflict));
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            Assert.False(await db.AttemptAnswers.AnyAsync(x => x.AttemptId == attemptId && x.ExamQuestionId == paper.EssayId));
            Assert.Equal(ExamAttemptStatus.Active, (await db.ExamAttempts.SingleAsync(x => x.AttemptId == attemptId)).Status);
        }

        var submitId = Guid.NewGuid();
        var finalId = Guid.NewGuid();
        var submit = new
        {
            operationId = submitId,
            finalAnswers = new object[]
            {
                new { operationId = saveId, attemptQuestionId = paper.SingleId, baseRevision = 0, revision = 1, answer = new { kind = "Single", selectedOptionIds = new[] { paper.SingleOptions[0] } } },
                new { operationId = finalId, attemptQuestionId = paper.MultipleId, baseRevision = 0, revision = 1,
                    answer = new { kind = "Multiple", selectedOptionIds = new[] { paper.MultipleOptions[2], paper.MultipleOptions[0] } } }
            }
        };
        var submitted = await DataAsync(await SubmitAsync(scenario, attemptId, submit));
        var receipt = submitted.GetProperty("receipt");
        Assert.Equal("Submitted", receipt.GetProperty("status").GetString());
        Assert.Equal("Student", receipt.GetProperty("reason").GetString());
        Assert.Equal(64, receipt.GetProperty("answerDigest").GetString()!.Length);
        var revisions = receipt.GetProperty("answerRevisions").EnumerateArray().ToDictionary(x => x.GetProperty("attemptQuestionId").GetGuid(), x => x.GetProperty("revision").GetInt64());
        Assert.Equal(1, revisions[paper.SingleId]);
        Assert.Equal(1, revisions[paper.MultipleId]);
        Assert.Equal(0, revisions[paper.EssayId]);
        var results = submitted.GetProperty("finalAnswerResults").EnumerateArray().ToDictionary(x => x.GetProperty("operationId").GetGuid(), x => x.GetProperty("outcome").GetString());
        Assert.Equal("AlreadyAccepted", results[saveId]);
        Assert.Equal("Accepted", results[finalId]);

        _clock.Now = _clock.Now.AddMinutes(1);
        var retried = await DataAsync(await SubmitAsync(scenario, attemptId, submit));
        Assert.Equal(receipt.GetRawText(), retried.GetProperty("receipt").GetRawText());
        Assert.Equal("OPERATION_ID_REUSED", await ErrorAsync(await SubmitAsync(scenario, attemptId, new { operationId = submitId, finalAnswers = Array.Empty<object>() }), HttpStatusCode.Conflict));
        var late = await DataAsync(await SubmitAsync(scenario, attemptId, new
        {
            operationId = Guid.NewGuid(),
            finalAnswers = new object[] { new { operationId = Guid.NewGuid(), attemptQuestionId = paper.EssayId, baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "late" } } }
        }));
        Assert.Equal(receipt.GetProperty("receiptId").GetGuid(), late.GetProperty("receipt").GetProperty("receiptId").GetGuid());
        var lateResult = late.GetProperty("finalAnswerResults")[0];
        Assert.Equal("NotApplied", lateResult.GetProperty("outcome").GetString());
        Assert.Equal("ATTEMPT_FINALIZED", lateResult.GetProperty("reason").GetString());
        Assert.Equal("ATTEMPT_FINALIZED", await ErrorAsync(
            await SaveAsync(scenario, attemptId, paper.EssayId, new { operationId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "x" } }), HttpStatusCode.Conflict));

        var statuses = await DataAsync(await SendAsync(HttpMethod.Post, $"/exam-attempts/{attemptId}/operations/status", scenario.Student,
            new { operationIds = new[] { saveId, submitId, Guid.NewGuid() } }));
        var operations = statuses.GetProperty("operations").EnumerateArray().ToList();
        Assert.Equal("SaveAnswer", operations[0].GetProperty("operationType").GetString());
        Assert.Equal(1, operations[0].GetProperty("acceptedRevision").GetInt64());
        Assert.Equal("Submit", operations[1].GetProperty("operationType").GetString());
        Assert.Equal(JsonValueKind.Null, operations[1].GetProperty("acceptedRevision").ValueKind);
        Assert.False(operations[2].GetProperty("found").GetBoolean());

        var recovered = await DataAsync(await SendAsync(HttpMethod.Get, $"/exam-attempts/{attemptId}", scenario.Student));
        Assert.Equal("Submitted", recovered.GetProperty("status").GetString());
        Assert.Equal(0, recovered.GetProperty("remainingSeconds").GetInt64());
        Assert.Equal(receipt.GetRawText(), recovered.GetProperty("receipt").GetRawText());
        var entry = await DataAsync(await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/entry-status", scenario.Student));
        Assert.Equal("Submitted", entry.GetProperty("state").GetString());
        var checkedOut = await DataAsync(await SendAsync(HttpMethod.Put, $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{scenario.EnrollmentId}/check-out", scenario.Chief));
        Assert.Equal("CheckedOut", checkedOut.GetProperty("attendanceStatus").GetString());
        await using var verify = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Single(await verify.AuditLogs.Where(x => x.Action == "SubmitExamAttempt" && x.EntityId == attemptId).ToListAsync());
    }

    [Fact]
    public async Task Deadline_FinalizesOnTheNextRequest_EvenWhenTheWriteIsRejected()
    {
        var scenario = await SetupAsync();
        var attemptId = await StartedAttemptAsync(scenario);
        var paper = scenario.Paper;
        var saveId = Guid.NewGuid();
        await DataAsync(await SaveAsync(scenario, attemptId, paper.SingleId, Single(saveId, 0, paper.SingleOptions[2])));
        _clock.Now = _clock.Now.AddMinutes(60);

        Assert.Equal("DEADLINE_REACHED", await ErrorAsync(await SaveAsync(scenario, attemptId, paper.EssayId,
            new { operationId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "late" } }), HttpStatusCode.Conflict));
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var attempt = await db.ExamAttempts.SingleAsync(x => x.AttemptId == attemptId);
            Assert.Equal(ExamAttemptStatus.Submitted, attempt.Status);
            Assert.Equal(ExamSubmissionReason.Deadline, attempt.SubmissionReason);
            Assert.Equal(attempt.DeadlineAt, attempt.SubmittedAt);
            Assert.NotNull(attempt.ReceiptId);
            Assert.False(await db.AttemptAnswers.AnyAsync(x => x.AttemptId == attemptId && x.ExamQuestionId == paper.EssayId));
        }

        // A retried save accepted before the deadline keeps its original acknowledgement.
        var retried = await DataAsync(await SaveAsync(scenario, attemptId, paper.SingleId, Single(saveId, 0, paper.SingleOptions[2])));
        Assert.Equal(1, retried.GetProperty("acceptedRevision").GetInt64());
        Assert.Equal("Submitted", retried.GetProperty("status").GetString());
        var submitted = await DataAsync(await SubmitAsync(scenario, attemptId, new
        {
            operationId = Guid.NewGuid(),
            finalAnswers = new object[] { new { operationId = Guid.NewGuid(), attemptQuestionId = paper.EssayId, baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "late" } } }
        }));
        Assert.Equal("Deadline", submitted.GetProperty("receipt").GetProperty("reason").GetString());
        Assert.Equal("NotApplied", submitted.GetProperty("finalAnswerResults")[0].GetProperty("outcome").GetString());
        await using var verify = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Single(await verify.AuditLogs.Where(x => x.Action == "FinalizeExamAttemptAtDeadline" && x.EntityId == attemptId).ToListAsync());
    }

    [Fact]
    public async Task Deadline_SubmitAtCutoffReturnsDeadlineReceipt_WithoutApplyingFinalAnswers()
    {
        var scenario = await SetupAsync();
        var attemptId = await StartedAttemptAsync(scenario);
        _clock.Now = _clock.Now.AddMinutes(60);
        var submitted = await DataAsync(await SubmitAsync(scenario, attemptId, new
        {
            operationId = Guid.NewGuid(),
            finalAnswers = new object[] { new { operationId = Guid.NewGuid(), attemptQuestionId = scenario.Paper.EssayId, baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "late" } } }
        }));
        Assert.Equal("Deadline", submitted.GetProperty("receipt").GetProperty("reason").GetString());
        var result = submitted.GetProperty("finalAnswerResults")[0];
        Assert.Equal("NotApplied", result.GetProperty("outcome").GetString());
        Assert.Equal("DEADLINE_REACHED", result.GetProperty("reason").GetString());
        Assert.All(submitted.GetProperty("receipt").GetProperty("answerRevisions").EnumerateArray(), x => Assert.Equal(0, x.GetProperty("revision").GetInt64()));
    }

    [Fact]
    public async Task OnlyTheOwningStudentCanAccessAnAttempt()
    {
        var scenario = await SetupAsync();
        var attemptId = await StartedAttemptAsync(scenario);
        var path = $"/exam-attempts/{attemptId}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, path, scenario.Chief)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StartAsync(scenario, scenario.Chief)).StatusCode);
        Assert.Equal("RESOURCE_NOT_FOUND", await ErrorAsync(await SendAsync(HttpMethod.Get, path, scenario.OtherStudent), HttpStatusCode.NotFound));
        Assert.Equal("RESOURCE_NOT_FOUND", await ErrorAsync(await SendAsync(HttpMethod.Put, $"{path}/answers/{scenario.Paper.SingleId}", scenario.OtherStudent,
            Single(Guid.NewGuid(), 0, scenario.Paper.SingleOptions[0])), HttpStatusCode.NotFound));
        Assert.Equal("RESOURCE_NOT_FOUND", await ErrorAsync(await SendAsync(HttpMethod.Post, $"{path}/submit", scenario.OtherStudent,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }), HttpStatusCode.NotFound));
        Assert.Equal("RESOURCE_NOT_FOUND", await ErrorAsync(await SendAsync(HttpMethod.Post, $"{path}/operations/status", scenario.OtherStudent,
            new { operationIds = new[] { Guid.NewGuid() } }), HttpStatusCode.NotFound));
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, $"{path}/operations/status", scenario.Student,
            new { operationIds = Array.Empty<Guid>() })).StatusCode);
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Equal(ExamAttemptStatus.Active, (await db.ExamAttempts.SingleAsync(x => x.AttemptId == attemptId)).Status);
        Assert.False(await db.AttemptAnswers.AnyAsync(x => x.AttemptId == attemptId));
    }

    [Fact]
    public async Task StatusReaderReportsNotStartedOnlyWithoutAnAttemptRow()
    {
        var scenario = await SetupAsync();
        var attemptId = await StartedAttemptAsync(scenario);
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var reader = new ExamAttemptStatusReader(new LearnAble.BE.Repositories.Implementations.ExamAttemptRepository(db));
        var other = await db.ExamEnrollments.SingleAsync(x => x.ExamScheduleId == scenario.ScheduleId && x.EnrollmentId != scenario.EnrollmentId);
        var statuses = await reader.GetStatusesAsync(new[] { scenario.EnrollmentId, other.EnrollmentId }, CancellationToken.None);
        Assert.Equal(LearnAble.BE.Services.DTOs.ExamAttemptProgress.InProgress, statuses[scenario.EnrollmentId].Progress);
        Assert.Equal(attemptId, statuses[scenario.EnrollmentId].AttemptId);
        Assert.Equal(LearnAble.BE.Services.DTOs.ExamAttemptProgress.NotStarted, statuses[other.EnrollmentId].Progress);
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
    }
}
