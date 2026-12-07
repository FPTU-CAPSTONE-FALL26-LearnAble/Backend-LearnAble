using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class PracticeApiTests
{
    [Fact]
    public async Task SelfPacedCodingUsesExactAttemptAndPendingScoresNeverAppearAsZero()
    {
        var s = await Setup();
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var row = await db.ExamQuestions.SingleAsync(q => q.ExamQuestionId == s.Paper.SingleId);
            var frozen = JsonSerializer.Deserialize<LearnAble.BE.Services.DTOs.FrozenQuestion>(row.QuestionSnapshot, json)!;
            frozen = frozen with
            {
                QuestionType = LearnAble.BE.Services.Enums.QuestionType.Coding,
                Options = [],
                Coding = new("Read a line", "Print a line", "One line", "print(input())", 2, 5, 128000,
                    [new("public", "public", 1, true), new("HIDDEN-SELF-PACED", "hidden", 1, false)])
            };
            row.QuestionSnapshot = JsonSerializer.Serialize(frozen, json); await db.SaveChangesAsync();
        }
        var activity = await SelfActivity(s); var id = activity.GetProperty("activityId").GetGuid();
        var first = await Data(await StartSelf(s, id)); var firstId = first.GetProperty("attemptId").GetGuid();
        Assert.DoesNotContain("HIDDEN-SELF-PACED", first.GetRawText());
        var save = new
        {
            operationId = Guid.NewGuid(),
            attemptQuestionId = s.Paper.SingleId,
            baseRevision = 0,
            revision = 1,
            answer = new { kind = "Coding", languageCode = "python3", sourceCode = "print(input()) # first attempt" }
        };
        await Data(await Send(SelfAttempt(firstId) + "/answers", s.Student, HttpMethod.Put, save));
        var path = Student(id) + $"/attempts/{firstId}/questions/{s.Paper.SingleId}/code-submissions";
        await Data(await Send(path, s.Student, HttpMethod.Post, new { operationId = Guid.NewGuid(), expectedRevision = 1 }));
        await Data(await SubmitSelf(s, firstId));
        var pending = await Data(await Send(SelfAttempt(firstId) + "/result", s.Student));
        Assert.Equal("CodingPending", pending.GetProperty("result").GetProperty("gradingStatus").GetString());
        Assert.Equal(JsonValueKind.Null, pending.GetProperty("result").GetProperty("totalScore").ValueKind);
        var next = await Data(await StartSelf(s, id)); var secondId = next.GetProperty("attemptId").GetGuid();
        Assert.Empty(next.GetProperty("answers").EnumerateArray());
        Assert.Contains("first attempt", (await Data(await Send(SelfAttempt(firstId), s.Student))).GetRawText());
        Assert.False((await Send(path, s.Student, HttpMethod.Post, new { operationId = Guid.NewGuid(), expectedRevision = 1 })).IsSuccessStatusCode);
        var history = await Data(await Send(path, s.Student)); Assert.NotEmpty(history.EnumerateArray());
        await using var verify = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await verify.Set<CodingSubmission>().AnyAsync(j => j.PracticeAttemptId == secondId));
    }

    [Fact]
    public async Task SelfPacedInvalidFinalAnswerRollsBackEarlierAnswersAndKeepsAttemptActive()
    {
        var s = await Setup(); var activity = await SelfActivity(s); var id = activity.GetProperty("activityId").GetGuid();
        var first = await Data(await StartSelf(s, id)); var firstId = first.GetProperty("attemptId").GetGuid();
        var response = await Send(SelfAttempt(firstId) + "/submit", s.Student, HttpMethod.Post, new
        {
            operationId = Guid.NewGuid(),
            finalAnswers = new[] {
                new { operationId = Guid.NewGuid(), attemptQuestionId = s.Paper.EssayId, baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "Must not persist" } },
                new { operationId = Guid.NewGuid(), attemptQuestionId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "Unknown question" } }
            }
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var current = await Data(await Send(SelfAttempt(firstId), s.Student));
        Assert.Equal("Active", current.GetProperty("status").GetString()); Assert.Empty(current.GetProperty("answers").EnumerateArray());
    }
    public async Task VerifySelfPacedConcurrentStarts()
    {
        var s = await Setup(); var activity = await SelfActivity(s); var id = activity.GetProperty("activityId").GetGuid();
        var operation = Guid.NewGuid();
        var repeated = await Task.WhenAll(StartSelf(s, id, operation), StartSelf(s, id, operation));
        var first = await Data(repeated[0]); var second = await Data(repeated[1]);
        Assert.Equal(first.GetProperty("attemptId").GetGuid(), second.GetProperty("attemptId").GetGuid());
        await Data(await SubmitSelf(s, first.GetProperty("attemptId").GetGuid()));
        var competing = await Task.WhenAll(StartSelf(s, id), StartSelf(s, id));
        Assert.Single(competing, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(competing, r => r.StatusCode == HttpStatusCode.Conflict);
    }
    private static string Activity(Guid id) => $"/me/practice-activities/{id}";
    private static string SelfAttempt(Guid id) => $"/me/practice-attempts/{id}";
    private async Task<JsonElement> SelfActivity(Scenario s, int? duration = null, bool showAnswers = false, string scope = "University")
    {
        var created = await Data(await Send("/lecturer/practice-activities", s.Lecturer, HttpMethod.Post,
            new { examPaperId = s.Paper.PaperId, name = "Self paced " + Guid.NewGuid().ToString("N"), durationMinutes = duration, showAnswers, accessScope = scope }));
        return await Data(await Send($"/lecturer/practice-activities/{created.GetProperty("activityId").GetGuid()}/publish", s.Lecturer, HttpMethod.Post,
            new { expectedRevision = created.GetProperty("revision").GetGuid() }));
    }
    private Task<HttpResponseMessage> StartSelf(Scenario s, Guid id, Guid? operation = null) => Send(Activity(id) + "/attempts", s.Student, HttpMethod.Post,
        new { operationId = operation ?? Guid.NewGuid() });
    private Task<HttpResponseMessage> SubmitSelf(Scenario s, Guid id) => Send(SelfAttempt(id) + "/submit", s.Student, HttpMethod.Post,
        new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() });

    [Fact]
    public async Task SelfPacedKeepsIndependentAttemptsAndIdempotentStartWithoutRosterOrDeadline()
    {
        var swagger = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var startSchema = swagger.GetProperty("paths").GetProperty("/api/v1/me/practice-activities/{id}/attempts").GetProperty("post").GetProperty("responses");
        Assert.True(startSchema.GetProperty("201").TryGetProperty("content", out _));
        Assert.True(startSchema.GetProperty("409").TryGetProperty("content", out _));
        var s = await Setup(); var activity = await SelfActivity(s); var id = activity.GetProperty("activityId").GetGuid();
        var catalog = await Data(await Send($"/me/practice-activities?search=Self%20paced&pageSize=100", s.Student));
        Assert.Contains(catalog.GetProperty("items").EnumerateArray(), x => x.GetProperty("activityId").GetGuid() == id);
        var operation = Guid.NewGuid(); var first = await Data(await StartSelf(s, id, operation)); var firstId = first.GetProperty("attemptId").GetGuid();
        Assert.Equal(JsonValueKind.Null, first.GetProperty("deadlineAt").ValueKind);
        Assert.Equal(1, first.GetProperty("attemptNumber").GetInt32());
        Assert.Equal(firstId, (await Data(await StartSelf(s, id, operation))).GetProperty("attemptId").GetGuid());
        var conflict = await StartSelf(s, id); Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(firstId, (await conflict.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("activeAttemptId").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post)).StatusCode);
        Assert.DoesNotContain(ExamAttemptTestData.ReferenceAnswerSecret, first.GetRawText());
        await Data(await Send(SelfAttempt(firstId) + "/answers", s.Student, HttpMethod.Put, new
        {
            operationId = Guid.NewGuid(),
            attemptQuestionId = s.Paper.EssayId,
            baseRevision = 0,
            revision = 1,
            answer = new { kind = "Essay", text = "First attempt answer" }
        }));
        await Data(await SubmitSelf(s, firstId));
        var second = await Data(await StartSelf(s, id)); var secondId = second.GetProperty("attemptId").GetGuid();
        Assert.NotEqual(firstId, secondId); Assert.Equal(2, second.GetProperty("attemptNumber").GetInt32());
        Assert.Empty(second.GetProperty("answers").EnumerateArray());
        Assert.Equal(firstId, (await Data(await StartSelf(s, id, operation))).GetProperty("attemptId").GetGuid());
        var original = await Data(await Send(SelfAttempt(firstId), s.Student));
        Assert.Contains("First attempt answer", original.GetRawText());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(SelfAttempt(firstId) + "/answers", s.Student, HttpMethod.Put,
            new { operationId = Guid.NewGuid(), attemptQuestionId = s.Paper.EssayId, baseRevision = 1, revision = 2, answer = new { kind = "Essay", text = "Stale tab" } })).StatusCode);
        var history = await Data(await Send(Activity(id) + "/attempts?pageSize=1&page=2", s.Student));
        Assert.Equal(2, history.GetProperty("totalCount").GetInt32());
        Assert.Equal(firstId, Assert.Single(history.GetProperty("items").EnumerateArray()).GetProperty("attemptId").GetGuid());
        Assert.DoesNotContain("First attempt answer", history.GetRawText());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Single(await db.Set<PracticeParticipant>().Where(p => p.PracticeSessionId == id).ToListAsync());
        Assert.Equal(2, await db.Set<PracticeAttempt>().CountAsync(a => a.Participant.PracticeSessionId == id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelfPacedAutoReleasesOnlyAfterManualGradingAndHonorsAnswerPolicy(bool showAnswers)
    {
        var s = await Setup(); var activity = await SelfActivity(s, showAnswers: showAnswers); var id = activity.GetProperty("activityId").GetGuid();
        var attempt = await Data(await StartSelf(s, id)); var attemptId = attempt.GetProperty("attemptId").GetGuid();
        await Data(await SubmitSelf(s, attemptId));
        var pending = await Data(await Send(SelfAttempt(attemptId) + "/result", s.Student));
        Assert.Equal("NeedsManual", pending.GetProperty("result").GetProperty("gradingStatus").GetString());
        Assert.Equal(JsonValueKind.Null, pending.GetProperty("result").GetProperty("totalScore").ValueKind);
        Assert.Equal(JsonValueKind.Null, pending.GetProperty("review").ValueKind);
        var grading = await Data(await Send($"/lecturer/practice-attempts/{attemptId}/grading", s.Lecturer));
        await Data(await Send($"/lecturer/practice-attempts/{attemptId}/grading/{s.Paper.EssayId}", s.Lecturer, HttpMethod.Put,
            new { expectedRevision = grading.GetProperty("revision").GetGuid(), score = 1m, feedback = "Practice feedback" }));
        var result = await Data(await Send(SelfAttempt(attemptId) + "/result", s.Student));
        Assert.Equal("Complete", result.GetProperty("result").GetProperty("gradingStatus").GetString());
        Assert.Equal(1m, result.GetProperty("result").GetProperty("totalScore").GetDecimal());
        Assert.Equal(showAnswers ? JsonValueKind.Array : JsonValueKind.Null, result.GetProperty("review").ValueKind);
        if (!showAnswers) { Assert.DoesNotContain(ExamAttemptTestData.ReferenceAnswerSecret, result.GetRawText()); }
        var progress = await Data(await Send(Activity(id) + "/progress", s.Student));
        Assert.Equal(attemptId, progress.GetProperty("bestAttemptId").GetGuid()); Assert.Equal(1m, progress.GetProperty("bestScore").GetDecimal());
        await Data(await StartSelf(s, id));
        progress = await Data(await Send(Activity(id) + "/progress", s.Student));
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("latestScore").ValueKind); Assert.Equal(1m, progress.GetProperty("bestScore").GetDecimal());
    }

    [Fact]
    public async Task SelfPacedUnpublishBlocksNewStartsButPreservesResumeAndHistory()
    {
        var s = await Setup(); var activity = await SelfActivity(s); var id = activity.GetProperty("activityId").GetGuid();
        var attempt = await Data(await StartSelf(s, id)); var attemptId = attempt.GetProperty("attemptId").GetGuid();
        await Data(await Send($"/lecturer/practice-activities/{id}/unpublish", s.Lecturer, HttpMethod.Post, new { expectedRevision = activity.GetProperty("revision").GetGuid() }));
        Assert.Equal(HttpStatusCode.Conflict, (await StartSelf(s, id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(SelfAttempt(attemptId), s.Student)).StatusCode);
        await Data(await SubmitSelf(s, attemptId));
        Assert.Equal(HttpStatusCode.OK, (await Send(Activity(id) + "/attempts", s.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(SelfAttempt(attemptId), s.Outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send($"/lecturer/practice-attempts/{attemptId}/grading", s.OtherLecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send("/me/practice-activities", s.Examiner)).StatusCode);
        var inactive = await Data(await Send(Activity(id), s.Student)); Assert.False(inactive.GetProperty("canStart").GetBoolean());
    }

    [Fact]
    public async Task SelfPacedTimedAttemptAutoSubmitsAndUntimedAttemptNeverGetsSyntheticDeadline()
    {
        var s = await Setup(); var activity = await SelfActivity(s, 1); var id = activity.GetProperty("activityId").GetGuid();
        var first = await Data(await StartSelf(s, id)); var attemptId = first.GetProperty("attemptId").GetGuid();
        Assert.Equal(_clock.Now.AddMinutes(1), first.GetProperty("deadlineAt").GetDateTimeOffset());
        _clock.Now = _clock.Now.AddMinutes(2);
        await using (var scope = _app.Services.CreateAsyncScope()) { await scope.ServiceProvider.GetRequiredService<IPracticeService>().FinalizeDueAsync(default); }
        var ended = await Data(await Send(SelfAttempt(attemptId), s.Student));
        Assert.Equal("Submitted", ended.GetProperty("status").GetString()); Assert.Equal("Deadline", ended.GetProperty("submissionReason").GetString());
        Assert.Equal(2, (await Data(await StartSelf(s, id))).GetProperty("attemptNumber").GetInt32());
        var untimed = await SelfActivity(s); var unlimited = await Data(await StartSelf(s, untimed.GetProperty("activityId").GetGuid()));
        _clock.Now = _clock.Now.AddYears(1);
        Assert.Equal("Active", (await Data(await Send(SelfAttempt(unlimited.GetProperty("attemptId").GetGuid()), s.Student))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task SelfPacedAbandonIsExplicitIdempotentAndDoesNotPublishAZeroGrade()
    {
        var s = await Setup(); var activity = await SelfActivity(s); var id = activity.GetProperty("activityId").GetGuid();
        var first = await Data(await StartSelf(s, id)); var attemptId = first.GetProperty("attemptId").GetGuid();
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(SelfAttempt(attemptId) + "/abandon", s.Student, HttpMethod.Post,
            new { operationId = Guid.NewGuid(), expectedRevision = Guid.NewGuid() })).StatusCode);
        var request = new { operationId = Guid.NewGuid(), expectedRevision = first.GetProperty("revision").GetGuid() };
        await Data(await Send(SelfAttempt(attemptId) + "/abandon", s.Student, HttpMethod.Post, request));
        await Data(await Send(SelfAttempt(attemptId) + "/abandon", s.Student, HttpMethod.Post, request));
        var result = await Data(await Send(SelfAttempt(attemptId) + "/result", s.Student));
        Assert.Equal("Abandoned", result.GetProperty("result").GetProperty("participation").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("result").GetProperty("totalScore").ValueKind);
        Assert.Equal(2, (await Data(await StartSelf(s, id))).GetProperty("attemptNumber").GetInt32());
    }

    [Fact]
    public async Task SelfPacedCurriculumScopeRequiresSubjectMembershipAndDoesNotCrossUniversities()
    {
        var s = await Setup(); var activity = await SelfActivity(s, scope: "Curriculum"); var id = activity.GetProperty("activityId").GetGuid();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var student = await db.StudentProfiles.SingleAsync(p => p.UserId == s.Student.UserId);
        var subjectId = (await db.ExamSubjects.FindAsync(s.ExamId))!.SubjectId;
        var link = await db.Set<CurriculumSubject>().SingleOrDefaultAsync(c => c.CurriculumId == student.CurriculumId && c.SubjectId == subjectId);
        if (link is not null) { db.Remove(link); await db.SaveChangesAsync(); }
        var missing = await Data(await Send("/me/practice-activities?pageSize=100", s.Student));
        Assert.DoesNotContain(missing.GetProperty("items").EnumerateArray(), x => x.GetProperty("activityId").GetGuid() == id);
        Assert.False((await StartSelf(s, id)).IsSuccessStatusCode);
        db.Add(new CurriculumSubject { CurriculumId = student.CurriculumId, SubjectId = subjectId }); await db.SaveChangesAsync();
        await Data(await StartSelf(s, id));
        var outsider = (await db.AppUsers.FindAsync(s.Outsider.UserId))!;
        outsider.UniversityId = (await db.Universities.FirstAsync(u => u.UniversityId != s.Student.UniversityId)).UniversityId;
        s.Outsider.UniversityId = outsider.UniversityId; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Activity(id), s.Outsider)).StatusCode);
    }
}
