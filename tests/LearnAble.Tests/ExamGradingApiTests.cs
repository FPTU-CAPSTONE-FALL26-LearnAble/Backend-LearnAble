using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly RoomOperationClock _clock = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    internal sealed record Scenario(AppUser Examiner, AppUser Lecturer, AppUser OtherLecturer, AppUser Student, Guid ScheduleId, Guid AttemptId, Guid EssayId);

    public ExamGradingApiTests(AudioApiFactory factory) : this(factory, false) { }

    internal ExamGradingApiTests(AudioApiFactory factory, bool disableBackgroundWorkers)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            // Signal lifecycle tests drive maintenance explicitly with their own clock.
            if (disableBackgroundWorkers) services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>();
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));
        _client = _application.CreateClient();
    }

    internal async Task<Scenario> Setup()
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var profile = await db.StudentProfiles.Include(p => p.AppUser).FirstAsync(p => p.AppUser.Status == UserStatus.Active);
        var university = profile.AppUser.UniversityId!.Value;
        AppUser User(UserRole role) => new() { UniversityId = university, Role = role, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = role.ToString() };
        var examiner = User(UserRole.Examiner);
        var lecturer = User(UserRole.Lecturer);
        var other = User(UserRole.Lecturer);
        var subject = await db.Subjects.FirstAsync(s => s.UniversityId == university);
        var semester = await db.Semesters.FirstAsync(s => s.UniversityId == university);
        var type = new ExamType { UniversityId = university, Code = Guid.NewGuid().ToString("N"), Name = "Grading" };
        var exam = new ExamSubject { SubjectId = subject.SubjectId, SemesterId = semester.SemesterId, ExamTypeId = type.ExamTypeId, CreatedBy = examiner.UserId, Name = "Grading", Status = ExamSubjectStatus.Ready, DurationMinutes = 60, PassScore = 3 };
        var room = new ExamRoom { UniversityId = university, RoomCode = Guid.NewGuid().ToString("N"), Name = "Grading room" };
        var shift = new ExamShift { ExamRoomId = room.ExamRoomId, StartsAt = _clock.Now.AddHours(-3), EndsAt = _clock.Now.AddHours(-1), Name = "Ended" };
        var schedule = new ExamSchedule { ExamSubjectId = exam.ExamSubjectId, ExamShiftId = shift.ExamShiftId, Status = ExamScheduleStatus.Open,
            EntryOpensAt = shift.StartsAt, EntryClosesAt = shift.StartsAt.AddMinutes(30), OpenedAt = shift.StartsAt, OpenedBy = lecturer.UserId };
        var enrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = profile.UserId };
        db.AddRange(examiner, lecturer, other, new LecturerProfile { UserId = lecturer.UserId }, new LecturerProfile { UserId = other.UserId }, type, exam, room, shift, schedule, enrollment);
        var paper = ExamAttemptTestData.AddPublishedPaper(db, exam, type, lecturer);
        schedule.ExamPaperId = paper.PaperId;
        await db.SaveChangesAsync();
        var attempt = new ExamAttempt { EnrollmentId = enrollment.EnrollmentId, ExamPaperId = paper.PaperId, PaperVersion = 1, Status = ExamAttemptStatus.Submitted,
            StartedAt = shift.StartsAt, DeadlineAt = shift.StartsAt.AddMinutes(60), ShiftEndsAt = shift.EndsAt, DurationMinutes = 60,
            SubmissionReason = ExamSubmissionReason.Student, SubmittedAt = shift.StartsAt.AddMinutes(50), FinalizedAt = shift.StartsAt.AddMinutes(50), ReceiptId = Guid.NewGuid(), ReceiptJson = "{\"answerDigest\":\"fixture\"}" };
        db.Add(attempt);
        foreach (var item in await db.ExamQuestions.Where(q => q.ExamPaperId == paper.PaperId).ToListAsync())
        {
            var frozen = JsonSerializer.Deserialize<FrozenQuestion>(item.QuestionSnapshot, Json)!;
            db.Add(new AttemptQuestionSnapshot { AttemptId = attempt.AttemptId, ExamQuestionId = item.ExamQuestionId,
                Position = item.DisplayOrder, QuestionType = (QuestionType)(int)frozen.QuestionType, ContentSnapshot = item.QuestionSnapshot,
                MaxScore = item.MaxScore, OptionOrder = JsonSerializer.Serialize(frozen.Options.Select(o => o.OptionId)) });
            var payload = new AnswerPayloadDto(frozen.QuestionType, frozen.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Essay ? null : frozen.Options.Where(o => o.IsCorrect).Select(o => o.OptionId).ToList(),
                frozen.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Essay ? "Student essay answer" : null);
            db.Add(new AttemptAnswer { AttemptId = attempt.AttemptId, ExamQuestionId = item.ExamQuestionId, AnswerPayload = JsonSerializer.Serialize(payload, Json), Revision = 1, LastOperationId = Guid.NewGuid(), ServerSavedAt = shift.StartsAt.AddMinutes(45) });
        }
        await db.SaveChangesAsync();
        return new Scenario(examiner, lecturer, other, profile.AppUser, schedule.ExamScheduleId, attempt.AttemptId, paper.EssayId);
    }

    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser user, object? body = null, string? etag = null)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }
        return _client.SendAsync(request);
    }
    internal static string Tag(HttpResponseMessage response) => response.Headers.ETag!.Tag;
    internal static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }
    internal async Task Grade(Scenario s)
    {
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await Data(preview);
        var response = await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: Tag(preview));
        Assert.Equal(1, (await Data(response)).GetProperty("graded").GetInt32());
    }
    internal async Task Assign(Scenario s, AppUser? lecturer = null, string? note = null)
    {
        var state = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner);
        await Data(state);
        await Data(await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner,
            new { lecturerId = (lecturer ?? s.Lecturer).UserId, note }, Tag(state)));
    }
    internal async Task ScoreEssay(Scenario s, decimal score = 1.5m)
    {
        var detail = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        await Data(detail);
        await Data(await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer,
            new { score, feedback = "Clear explanation" }, Tag(detail)));
    }

    [Fact]
    public async Task Automatic_And_Assigned_Manual_Grading_Uses_Frozen_Scores_And_Is_Idempotent()
    {
        var s = await Setup();
        await using (var setup = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var sourceIds = await setup.AttemptQuestionSnapshots.Where(q => q.AttemptId == s.AttemptId).Select(q => q.ExamQuestion.QuestionId).ToListAsync();
            foreach (var bankQuestion in await setup.Questions.Where(q => sourceIds.Contains(q.QuestionId)).ToListAsync())
            {
                bankQuestion.Content = "Edited in bank after the exam";
                bankQuestion.DefaultScore = 99;
                bankQuestion.Status = QuestionStatus.Draft;
            }
            await setup.SaveChangesAsync();
        }
        await Grade(s);
        await Assign(s);
        var detail = await Data(await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer));
        Assert.Single(detail.GetProperty("questions").EnumerateArray());
        Assert.Equal(4m, detail.GetProperty("autoScore").GetDecimal());
        Assert.Equal("NeedsManual", detail.GetProperty("gradingStatus").GetString());
        await ScoreEssay(s);
        var final = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.Equal(5.5m, final.GetProperty("totalScore").GetDecimal());
        Assert.Equal("Complete", final.GetProperty("gradingStatus").GetString());
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        var again = await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: Tag(preview)));
        Assert.Equal(0, again.GetProperty("graded").GetInt32());
        Assert.Equal(5.5m, (await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner))).GetProperty("totalScore").GetDecimal());
    }

    [Fact]
    public async Task Assignment_And_Roles_Protect_Essay_Grading_And_Stale_Writes()
    {
        var s = await Setup();
        await Grade(s);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Student)).StatusCode);
        await Assign(s);
        var old = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        await ScoreEssay(s);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 1 }, Tag(old))).StatusCode);
        await Assign(s, s.OtherLecturer, "Second marker");
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 1 }, Tag(old))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Examiner, new { score = 1 }, Tag(old))).StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
    }
}
