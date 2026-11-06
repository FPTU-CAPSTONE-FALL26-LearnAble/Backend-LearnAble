using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamTimeExtensionTests
{
    [PostgresExamFact]
    public async Task Extension_Rolls_Back_All_State_And_Serializes_Distinct_Commands_And_Identical_Retries()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var options = PostgresNotificationTests.Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new ExamTimeExtensionApiTests(factory);
        var s = await api.Setup();var before = await api.State(s);await ExamTimeExtensionApiTests.Data(before);
        var tag = ExamTimeExtensionApiTests.Tag(before);var operationId = Guid.NewGuid();
        var body = new { operationId, additionalMinutes = 15, reason = "Interruption" };
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Extend(s, body, tag)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(0, (await db.ExamAttempts.SingleAsync(a => a.AttemptId == s.AttemptId)).ExtraTimeMinutes);
            Assert.Equal(0, (await db.ExamEnrollments.SingleAsync(e => e.EnrollmentId == s.EnrollmentId)).ExtraTimeMinutes);
            Assert.False(await db.AuditLogs.AnyAsync(a => a.Id == operationId));
        }
        var distinct = await Task.WhenAll(
            api.Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = "First command" }, tag),
            api.Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 10, reason = "Second command" }, tag));
        Assert.Single(distinct, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(distinct, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        var other = await api.Setup();before = await api.State(other);await ExamTimeExtensionApiTests.Data(before);
        tag = ExamTimeExtensionApiTests.Tag(before);operationId = Guid.NewGuid();
        body = new { operationId, additionalMinutes = 15, reason = "Interruption" };
        var repeated = await Task.WhenAll(api.Extend(other, body, tag), api.Extend(other, body, tag));
        foreach (var response in repeated)
        {
            var data = await ExamTimeExtensionApiTests.Data(response);
            Assert.Equal(15, data.GetProperty("current").GetProperty("extraTimeMinutes").GetInt32());
        }
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.EntityId == s.AttemptId && a.Action == "ExtendExamAttemptTime"));
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Id == operationId));
        }
    }

    [PostgresExamFact]
    public async Task Submission_And_Deadline_Finalization_Cannot_Be_Reopened_By_An_Extension_Race()
    {
        var options = PostgresNotificationTests.Options();
        using var factory = new AudioApiFactory(options);
        using var api = new ExamTimeExtensionApiTests(factory);
        var s = await api.Setup();var before = await api.State(s);var state = await ExamTimeExtensionApiTests.Data(before);
        var oldDeadline = state.GetProperty("deadlineAt").GetDateTimeOffset();
        var responses = await Task.WhenAll(
            api.Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 10, reason = "Submission race" }, ExamTimeExtensionApiTests.Tag(before)),
            api.Send(HttpMethod.Post, $"/exam-attempts/{s.AttemptId}/submit", s.Student, new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        await ExamTimeExtensionApiTests.Data(responses[1]);
        Assert.True(responses[0].StatusCode is HttpStatusCode.OK or HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict);
        await using (var db = new LearnAbleDbContext(options))
        {
            var attempt = await db.ExamAttempts.SingleAsync(a => a.AttemptId == s.AttemptId);
            Assert.Equal(ExamAttemptStatus.Submitted, attempt.Status);
            Assert.Equal(responses[0].StatusCode == HttpStatusCode.OK ? oldDeadline.AddMinutes(10) : oldDeadline, attempt.DeadlineAt);
        }
        var other = await api.Setup();before = await api.State(other);state = await ExamTimeExtensionApiTests.Data(before);
        api.Clock.Now = state.GetProperty("deadlineAt").GetDateTimeOffset();
        var due = await Task.WhenAll(
            api.Extend(other, new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = "At deadline" }, ExamTimeExtensionApiTests.Tag(before)),
            api.Send(HttpMethod.Get, $"/exam-attempts/{other.AttemptId}", other.Student));
        Assert.True(due[0].StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed);
        await ExamTimeExtensionApiTests.Data(due[1]);
        await using (var db = new LearnAbleDbContext(options))
        {
            var attempt = await db.ExamAttempts.SingleAsync(a => a.AttemptId == other.AttemptId);
            Assert.Equal(ExamAttemptStatus.Submitted, attempt.Status);
            Assert.Equal(0, attempt.ExtraTimeMinutes);
            Assert.False(await db.AuditLogs.AnyAsync(a => a.EntityId == other.AttemptId && a.Action == "ExtendExamAttemptTime"));
        }
    }
}
