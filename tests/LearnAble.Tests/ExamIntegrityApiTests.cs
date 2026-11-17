using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamIntegrityApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    internal ExamGradingApiTests Api { get; }

    public ExamIntegrityApiTests(AudioApiFactory factory) : this(factory, false) { }

    internal ExamIntegrityApiTests(AudioApiFactory factory, bool disableBackgroundWorkers)
    {
        _factory = factory;
        Api = new ExamGradingApiTests(factory, disableBackgroundWorkers);
    }

    internal async Task<ExamGradingApiTests.Scenario> Setup()
    {
        var scenario = await Api.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        db.Add(new InvigilatorAssignment { ExamScheduleId = scenario.ScheduleId, LecturerId = scenario.Lecturer.UserId, AssignmentRole = InvigilatorRole.Chief });
        await db.SaveChangesAsync();
        return scenario;
    }

    internal Task<HttpResponseMessage> Report(ExamGradingApiTests.Scenario scenario, Guid? operationId = null, string reason = "Observed another application during the exam")
    {
        return Api.Send(HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/integrity/reports", scenario.Lecturer,
            new { operationId = operationId ?? Guid.NewGuid(), reportKind = "Suspected", reason, attemptOffsetMs = 0 });
    }

    internal Task<HttpResponseMessage> Resolve(ExamGradingApiTests.Scenario scenario, string tag, string decision, Guid? operationId = null)
    {
        return Api.Send(HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/integrity/resolve", scenario.Examiner,
            new { operationId = operationId ?? Guid.NewGuid(), decision, reason = "Reviewed the incident and available evidence" }, tag);
    }

    internal async Task<HttpResponseMessage> AutoGrade(ExamGradingApiTests.Scenario scenario)
    {
        var preview = await Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
        return await Api.Send(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/results/auto-grade", scenario.Examiner, etag: ExamGradingApiTests.Tag(preview));
    }

    [Fact]
    public async Task Pending_Report_Blocks_Grading_And_Dismissal_Allows_Normal_Grading()
    {
        var scenario = await Setup();
        var reported = await Report(scenario);
        var body = await ExamGradingApiTests.Data(reported);
        Assert.Equal("PendingReview", body.GetProperty("status").GetString());
        var preview = await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner));
        Assert.Equal(1, preview.GetProperty("pendingIntegrityReviews").GetInt32());
        Assert.Equal("PendingReview", preview.GetProperty("results").GetProperty("items")[0].GetProperty("integrityStatus").GetString());
        Assert.Contains(preview.GetProperty("blockingReasons").EnumerateArray(), reason => reason.GetString() == "INTEGRITY_REVIEW_PENDING");
        Assert.Equal(HttpStatusCode.Conflict, (await AutoGrade(scenario)).StatusCode);
        var assignment = await Api.Send(HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/grading-assignment", scenario.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, (await Api.Send(HttpMethod.Put, $"/exam-attempts/{scenario.AttemptId}/grading-assignment", scenario.Examiner,
            new { lecturerId = scenario.Lecturer.UserId }, ExamGradingApiTests.Tag(assignment))).StatusCode);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.False(await db.ExamResults.AnyAsync(result => result.AttemptId == scenario.AttemptId));
        }
        await ExamGradingApiTests.Data(await Resolve(scenario, ExamGradingApiTests.Tag(reported), "Dismissed"));
        await Api.Grade(scenario);
        await Api.Assign(scenario);
        await Api.ScoreEssay(scenario);
        await Api.Review(scenario);
        var ready = await Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
        Assert.True((await ExamGradingApiTests.Data(ready)).GetProperty("canRelease").GetBoolean());
    }

    [Fact]
    public async Task Invalidation_Preserves_Submission_Evidence_And_Releases_Status_Without_A_Score()
    {
        var scenario = await Setup();
        string? receipt;
        int answers;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            receipt = (await db.ExamAttempts.SingleAsync(attempt => attempt.AttemptId == scenario.AttemptId)).ReceiptJson;
            answers = await db.AttemptAnswers.CountAsync(answer => answer.AttemptId == scenario.AttemptId);
        }
        var report = await Report(scenario);
        await ExamGradingApiTests.Data(await Resolve(scenario, ExamGradingApiTests.Tag(report), "Invalidated"));
        var grade = await ExamGradingApiTests.Data(await AutoGrade(scenario));
        Assert.Equal(0, grade.GetProperty("graded").GetInt32());
        var preview = await Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
        var body = await ExamGradingApiTests.Data(preview);
        Assert.True(body.GetProperty("canRelease").GetBoolean());
        Assert.Equal(1, body.GetProperty("invalidated").GetInt32());
        Assert.Equal(0, body.GetProperty("ungraded").GetInt32());
        Assert.Equal("Invalidated", body.GetProperty("results").GetProperty("items")[0].GetProperty("participationStatus").GetString());
        await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/results/release", scenario.Examiner, etag: ExamGradingApiTests.Tag(preview)));
        var result = await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/result", scenario.Student));
        Assert.Equal("Invalidated", result.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("totalScore").ValueKind);
        await using var saved = new LearnAbleDbContext(_factory.DatabaseOptions);
        var attempt = await saved.ExamAttempts.SingleAsync(attempt => attempt.AttemptId == scenario.AttemptId);
        Assert.Equal(ExamAttemptStatus.Submitted, attempt.Status);
        Assert.Equal(receipt, attempt.ReceiptJson);
        Assert.Equal(answers, await saved.AttemptAnswers.CountAsync(answer => answer.AttemptId == scenario.AttemptId));
        Assert.False(await saved.ExamResults.AnyAsync(item => item.AttemptId == scenario.AttemptId));
    }

    [Fact]
    public async Task Reports_And_Decisions_Are_Idempotent_New_Evidence_Reopens_And_Stale_Decisions_Fail()
    {
        var scenario = await Setup();
        var operationId = Guid.NewGuid();
        var report = await Report(scenario, operationId);
        await ExamGradingApiTests.Data(await Report(scenario, operationId));
        Assert.Equal(HttpStatusCode.Conflict, (await Report(scenario, operationId, "Different incident")).StatusCode);
        var decisionId = Guid.NewGuid();
        var dismissed = await Resolve(scenario, ExamGradingApiTests.Tag(report), "Dismissed", decisionId);
        await ExamGradingApiTests.Data(dismissed);
        var reopened = await Report(scenario);
        var latest = await ExamGradingApiTests.Data(reopened);
        Assert.Equal("PendingReview", latest.GetProperty("status").GetString());
        Assert.Equal(3, latest.GetProperty("events").GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Resolve(scenario, ExamGradingApiTests.Tag(dismissed), "Invalidated")).StatusCode);
        var oldRetry = await ExamGradingApiTests.Data(await Resolve(scenario, ExamGradingApiTests.Tag(report), "Dismissed", decisionId));
        Assert.Equal("PendingReview", oldRetry.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await Api.Send(HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/integrity/resolve", scenario.Examiner,
            new { operationId = Guid.NewGuid(), decision = "Dismissed", reason = "Reviewed" })).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(3, await db.ExamAttemptIntegrityEvents.CountAsync(entry => entry.AttemptId == scenario.AttemptId));
    }

    [Fact]
    public async Task Only_Assigned_Invigilators_And_Examiners_Can_Access_And_Only_Examiner_Can_Resolve()
    {
        var scenario = await Setup();
        var report = await Report(scenario);
        await ExamGradingApiTests.Data(report);
        var path = $"/exam-attempts/{scenario.AttemptId}/integrity";
        Assert.Equal(HttpStatusCode.Forbidden, (await Api.Send(HttpMethod.Get, path, scenario.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Get, path, scenario.OtherLecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Post, path + "/reports", scenario.OtherLecturer,
            new { operationId = Guid.NewGuid(), reportKind = "Observed", reason = "Report" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Api.Send(HttpMethod.Post, path + "/resolve", scenario.Lecturer,
            new { operationId = Guid.NewGuid(), decision = "Invalidated", reason = "Decision" }, ExamGradingApiTests.Tag(report))).StatusCode);
        await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities", scenario.Lecturer));
        await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities/summary", scenario.Lecturer));
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities", scenario.OtherLecturer)).StatusCode);
        AppUser foreign;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            foreign = new AppUser
            {
                UniversityId = await db.Universities.Where(university => university.UniversityId != scenario.Student.UniversityId)
                .Select(university => university.UniversityId).FirstAsync(),
                Role = UserRole.Examiner,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com"
            };
            db.Add(foreign);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Get, path, foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/integrity-reviews", foreign)).StatusCode);
        var list = await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/integrity-reviews?status=PendingReview", scenario.Examiner));
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        await using var revoke = new LearnAbleDbContext(_factory.DatabaseOptions);
        var assignment = await revoke.InvigilatorAssignments.SingleAsync(item => item.ExamScheduleId == scenario.ScheduleId && item.LecturerId == scenario.Lecturer.UserId);
        revoke.Remove(assignment);
        await revoke.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Get, path, scenario.Lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Api.Send(HttpMethod.Get, $"/exam-attempts/{scenario.AttemptId}/activities", scenario.Lecturer)).StatusCode);
    }

    [Fact]
    public async Task New_Reports_Are_Rejected_After_Grading_Has_Started()
    {
        var scenario = await Setup();
        await Api.Grade(scenario);
        Assert.Equal(HttpStatusCode.Conflict, (await Report(scenario)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamAttemptIntegrityReviews.AnyAsync(review => review.AttemptId == scenario.AttemptId));
    }

    [Theory]
    [InlineData("", "Suspected", 0)]
    [InlineData("Reason", "0", 0)]
    [InlineData("Reason", "Suspected", -1)]
    [InlineData("Reason", "Suspected", 604800000)]
    public async Task Invalid_Reports_Do_Not_Create_A_Case(string reason, string kind, long offset)
    {
        var scenario = await Setup();
        Assert.Equal(HttpStatusCode.BadRequest, (await Api.Send(HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/integrity/reports", scenario.Lecturer,
            new { operationId = Guid.NewGuid(), reportKind = kind, reason, attemptOffsetMs = offset })).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamAttemptIntegrityReviews.AnyAsync(review => review.AttemptId == scenario.AttemptId));
    }

    internal async Task<ExamGradingApiTests.Scenario> Live()
    {
        using var attempts = new ExamAttemptTests(_factory);
        var live = await attempts.SetupAsync();
        var response = await attempts.StartAsync(live);
        var started = await ExamGradingApiTests.Data(response);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var examiner = new AppUser
        {
            UniversityId = live.Student.UniversityId,
            Role = UserRole.Examiner,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        db.Add(examiner);
        await db.SaveChangesAsync();
        return new(examiner, live.Chief, live.Chief, live.Student, live.ScheduleId, started.GetProperty("attemptId").GetGuid(), live.Paper.EssayId);
    }

    private Task<HttpResponseMessage> SaveAnswer(ExamGradingApiTests.Scenario scenario)
    {
        return Api.Send(HttpMethod.Put, $"/exam-attempts/{scenario.AttemptId}/answers/{scenario.EssayId}", scenario.Student,
            new { operationId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "My answer" } });
    }

    [Fact]
    public async Task Student_Can_Continue_And_Submit_While_Review_Is_Pending()
    {
        var scenario = await Live();
        await ExamGradingApiTests.Data(await Report(scenario));
        await ExamGradingApiTests.Data(await SaveAnswer(scenario));
        await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/submit", scenario.Student,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(ExamAttemptStatus.Submitted, (await db.ExamAttempts.SingleAsync(attempt => attempt.AttemptId == scenario.AttemptId)).Status);
        Assert.Equal(ExamIntegrityStatus.PendingReview, (await db.ExamAttemptIntegrityReviews.SingleAsync(review => review.AttemptId == scenario.AttemptId)).Status);
    }

    [Fact]
    public async Task Examiner_Invalidating_An_Active_Attempt_Stops_Further_Answers_And_Submission()
    {
        var scenario = await Live();
        await ExamGradingApiTests.Data(await SaveAnswer(scenario));
        var reported = await Report(scenario);
        await ExamGradingApiTests.Data(await Resolve(scenario, ExamGradingApiTests.Tag(reported), "Invalidated"));
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAnswer(scenario)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Api.Send(HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/submit", scenario.Student,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() })).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var attempt = await db.ExamAttempts.SingleAsync(item => item.AttemptId == scenario.AttemptId);
        Assert.Equal(ExamAttemptStatus.Cancelled, attempt.Status);
        Assert.NotNull(attempt.FinalizedAt);
        Assert.Single(await db.AttemptAnswers.Where(answer => answer.AttemptId == scenario.AttemptId).ToListAsync());
        var checkedOut = await ExamGradingApiTests.Data(await Api.Send(HttpMethod.Put,
            $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{attempt.EnrollmentId}/check-out", scenario.Lecturer));
        Assert.Equal("CheckedOut", checkedOut.GetProperty("attendanceStatus").GetString());
    }

    public void Dispose()
    {
        Api.Dispose();
    }
}
