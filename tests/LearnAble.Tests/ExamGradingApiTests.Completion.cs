using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests
{
    internal async Task<HttpResponseMessage> ConfirmMarking(Scenario scenario, bool completed = true, string? note = null)
    {
        var detail = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{scenario.AttemptId}/grading", scenario.Lecturer);
        await Data(detail);
        var response = await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{scenario.AttemptId}/grading/completion", scenario.Lecturer,
            new { completed, note }, Tag(detail));
        await Data(response);
        return response;
    }

    [Fact]
    public async Task Lecturer_Must_Confirm_Before_Review_And_Confirmation_Is_Visible_And_Idempotent()
    {
        var s = await Setup();
        await Grade(s);await Assign(s);await ScoreEssay(s);
        var before = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading/review", s.Examiner, new { reviewed = true }, Tag(before))).StatusCode);
        var preview = await Data(await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner));
        Assert.Equal(1, preview.GetProperty("unconfirmedMarking").GetInt32());
        var completion = await ConfirmMarking(s);
        var data = await Data(completion);
        Assert.Equal("Complete", data.GetProperty("gradingStatus").GetString());
        Assert.Equal(s.Lecturer.UserId, data.GetProperty("markingCompletedBy").GetGuid());
        await Review(s);
        var replay = await Data(await ConfirmMarking(s));
        Assert.Equal(data.GetProperty("markingCompletedAt").GetString(), replay.GetProperty("markingCompletedAt").GetString());
        var assignments = await Data(await Send(HttpMethod.Get, "/lecturer/grading-assignments", s.Lecturer));
        Assert.Contains(assignments.GetProperty("items").EnumerateArray(), item => item.GetProperty("attemptId").GetGuid() == s.AttemptId && item.GetProperty("markingCompletedBy").GetGuid() == s.Lecturer.UserId);
        preview = await Data(await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner));
        Assert.Equal(0, preview.GetProperty("unconfirmedMarking").GetInt32());
        Assert.True(preview.GetProperty("canRelease").GetBoolean());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "CompleteEssayMarking" && a.EntityId == s.AttemptId));
    }

    [Fact]
    public async Task Undo_Requires_Reason_And_Invalidates_Review_And_Blocks_Release()
    {
        var s = await Setup();await Grade(s);await Assign(s);await ScoreEssay(s);await Review(s);
        var detail = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/completion", s.Lecturer, new { completed = false }, Tag(detail))).StatusCode);
        await ConfirmMarking(s, false, "Recheck the essay");
        var state = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.True(!state.TryGetProperty("markingCompletedAt", out var completed) || completed.ValueKind == JsonValueKind.Null);
        Assert.True(!state.TryGetProperty("reviewedAt", out var reviewed) || reviewed.ValueKind == JsonValueKind.Null);
        Assert.Equal(5.5m, state.GetProperty("totalScore").GetDecimal());
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview))).StatusCode);
    }

    [Fact]
    public async Task Real_Changes_And_Reassignment_Reset_Completion_But_Identical_Grading_Preserves_It()
    {
        var s = await Setup();await Grade(s);await Assign(s);await ScoreEssay(s);await Review(s);
        await ScoreEssay(s);
        var replayGradebook = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: Tag(replayGradebook)));
        var detail = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.NotEqual(JsonValueKind.Null, detail.GetProperty("markingCompletedAt").ValueKind);
        await ScoreEssay(s, 0.5m);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var result = await db.ExamResults.SingleAsync(r => r.AttemptId == s.AttemptId);
            Assert.Null(result.MarkingCompletedAt);Assert.Null(result.ReviewedAt);
        }
        await Review(s);
        await Assign(s, s.OtherLecturer, "Replacement marker");
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var result = await db.ExamResults.SingleAsync(r => r.AttemptId == s.AttemptId);
            Assert.Null(result.MarkingCompletedAt);Assert.Null(result.ReviewedAt);
            Assert.Equal(4.5m, result.TotalScore);
        }
    }

    [Fact]
    public async Task Incomplete_Scores_Wrong_Marker_Missing_Completed_And_Stale_ETag_Are_Rejected()
    {
        var s = await Setup();await Grade(s);await Assign(s);
        var route = $"/lecturer/exam-attempts/{s.AttemptId}/grading/completion";
        var detail = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, route, s.Lecturer, new { completed = true }, Tag(detail))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, route, s.OtherLecturer, new { completed = true }, Tag(detail))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, route, s.Examiner, new { completed = true }, Tag(detail))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, route, s.Lecturer, new { note = "Missing state" }, Tag(detail))).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, route, s.Lecturer, new { completed = true })).StatusCode);
        await ScoreEssay(s);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, route, s.Lecturer, new { completed = true }, Tag(detail))).StatusCode);
    }

    [Fact]
    public async Task Mcq_Only_Attempts_Do_Not_Require_Marking_Confirmation()
    {
        var s = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            db.AttemptAnswers.RemoveRange(await db.AttemptAnswers.Where(a => a.AttemptId == s.AttemptId && a.ExamQuestionId == s.EssayId).ToListAsync());
            db.AttemptQuestionSnapshots.RemoveRange(await db.AttemptQuestionSnapshots.Where(q => q.AttemptId == s.AttemptId && q.QuestionType == QuestionType.Essay).ToListAsync());
            await db.SaveChangesAsync();
        }
        await Grade(s);
        var detail = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner);
        Assert.False((await Data(detail)).GetProperty("requiresMarkingConfirmation").GetBoolean());
        await Data(await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading/review", s.Examiner, new { reviewed = true }, Tag(detail)));
        var preview = await Data(await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner));
        Assert.Equal(0, preview.GetProperty("unconfirmedMarking").GetInt32());
        Assert.True(preview.GetProperty("canRelease").GetBoolean());
    }
}
