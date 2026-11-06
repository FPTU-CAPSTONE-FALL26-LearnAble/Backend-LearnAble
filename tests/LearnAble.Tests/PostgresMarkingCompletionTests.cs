using System.Net;
using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresMarkingCompletionTests
{
    [PostgresExamFact]
    public async Task Completion_Rolls_Back_With_Audit_And_Cannot_Race_An_Essay_Edit()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var options = PostgresNotificationTests.Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new ExamGradingApiTests(factory);
        var s = await api.Setup();await api.Grade(s);await api.Assign(s);await api.ScoreEssay(s);
        var detail = await api.Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        var tag = ExamGradingApiTests.Tag(detail);
        failure.Armed = true;
        var completion = $"/lecturer/exam-attempts/{s.AttemptId}/grading/completion";
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Send(HttpMethod.Put, completion, s.Lecturer, new { completed = true }, tag)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Null((await db.ExamResults.SingleAsync(r => r.AttemptId == s.AttemptId)).MarkingCompletedAt);
            Assert.False(await db.AuditLogs.AnyAsync(a => a.EntityId == s.AttemptId && a.Action == "CompleteEssayMarking"));
        }
        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Put, completion, s.Lecturer, new { completed = true }, tag),
            api.Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 0.5m }, tag));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        var assigned = await ExamGradingApiTests.Data(await api.Send(HttpMethod.Get, "/lecturer/grading-assignments", s.Lecturer));
        Assert.Contains(assigned.GetProperty("items").EnumerateArray(), item => item.GetProperty("attemptId").GetGuid() == s.AttemptId);
        await using (var db = new LearnAbleDbContext(options))
        {
            var result = await db.ExamResults.SingleAsync(r => r.AttemptId == s.AttemptId);
            Assert.True(result.MarkingCompletedAt.HasValue ? result.TotalScore == 5.5m : result.TotalScore == 4.5m);
        }
    }
}
