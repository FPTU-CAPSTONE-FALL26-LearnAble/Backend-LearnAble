using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests
{
    internal async Task Review(Scenario s)
    {
        await ConfirmMarking(s);
        var detail = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner);
        await Data(await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading/review", s.Examiner, new { reviewed = true }, Tag(detail)));
    }

    [Fact]
    public async Task Review_Then_Release_Exposes_Only_Student_Scores_And_Freezes_Writes()
    {
        var s = await Setup();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student)).StatusCode);
        await Grade(s);
        await Assign(s);
        var incomplete = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading/review", s.Examiner, new { reviewed = true }, Tag(incomplete))).StatusCode);
        await ScoreEssay(s);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student)).StatusCode);
        await Review(s);
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        Assert.True((await Data(preview)).GetProperty("canRelease").GetBoolean());
        var released = await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview)));
        var repeated = await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview)));
        Assert.Equal(released.GetProperty("releasedAt").GetString(), repeated.GetProperty("releasedAt").GetString());
        await using (var releaseDb = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var releaseEvent = Assert.Single(await releaseDb.Set<ResultReleaseEvent>().Where(e => e.SourceId == s.ScheduleId).ToListAsync());
            var deliveries = await releaseDb.Set<ResultReleaseDelivery>().Where(d => d.EventId == releaseEvent.EventId && d.StudentId == s.Student.UserId).ToListAsync();
            Assert.Equal(2, deliveries.Count);
            var notification = Assert.Single(deliveries.Where(d => d.Channel == "Notification"));
            await using var deliveryRepository = new LearnAble.BE.Repositories.Implementations.ResultReleaseWorkerRepository(_factory.DatabaseOptions);
            var processor = new LearnAble.BE.Services.Implementations.ResultReleaseProcessor(deliveryRepository,
                Moq.Mock.Of<LearnAble.BE.Services.Interfaces.ICredentialEmailSender>(),
                Microsoft.Extensions.Options.Options.Create(new LearnAble.BE.Services.Settings.CredentialEmailSettings()),
                Microsoft.Extensions.Options.Options.Create(new LearnAble.BE.Services.Settings.ResultReleaseMessagingOptions()), _clock);
            await processor.ProcessAsync(notification.DeliveryId, 0, default);
            Assert.Single(await releaseDb.Notifications.Where(n => n.DeduplicationKey == $"results:{notification.DeliveryId:D}").ToListAsync());
        }
        var studentResponse = await Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student);
        var student = await Data(studentResponse);
        Assert.Equal(5.5m, student.GetProperty("totalScore").GetDecimal());
        Assert.True(student.GetProperty("passed").GetBoolean());
        var text = await studentResponse.Content.ReadAsStringAsync();
        foreach (var secret in new[] { "referenceAnswer", "gradingCriteria", "isCorrect", "Student essay answer", "questionSnapshot" })
        {
            Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase);
        }
        var marker = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 2 }, Tag(marker))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/completion", s.Lecturer, new { completed = true }, Tag(marker))).StatusCode);
        var assignment = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner, new { lecturerId = s.OtherLecturer.UserId, note = "Too late" }, Tag(assignment))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "ReleaseExamScheduleResults" && a.EntityId == s.ScheduleId));
        Assert.Null((await db.ExamSubjects.SingleAsync(e => e.ExamSubjectId == db.ExamSchedules.Where(x => x.ExamScheduleId == s.ScheduleId).Select(x => x.ExamSubjectId).First())).ResultsReleasedAt);
    }

    [Fact]
    public async Task Changing_Essay_Or_Assignment_Invalidates_Review_And_Prevents_Release()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        var stalePreview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await ScoreEssay(s, 0.5m);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(stalePreview))).StatusCode);
        var detail = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.True(!detail.TryGetProperty("reviewedAt", out var reviewed) || reviewed.ValueKind == JsonValueKind.Null);
        await Review(s);
        await Assign(s, s.OtherLecturer, "Replacement marker");
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        var data = await Data(preview);
        Assert.False(data.GetProperty("canRelease").GetBoolean());
        Assert.Contains(data.GetProperty("blockingReasons").EnumerateArray(), reason => reason.GetString() == "REVIEW_INCOMPLETE");
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview))).StatusCode);
    }

    [Fact]
    public async Task Shift_Must_End_And_Student_Cannot_Read_Another_Students_Results()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var shift = await db.ExamSchedules.Include(x => x.ExamShift).SingleAsync(x => x.ExamScheduleId == s.ScheduleId);
        _clock.Now = shift.ExamShift.EndsAt.AddSeconds(-1);
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview))).StatusCode);
        var other = await db.AppUsers.FirstAsync(u => u.Role == LearnAble.BE.Repositories.Enums.UserRole.Student && u.UserId != s.Student.UserId && u.UniversityId == s.Student.UniversityId);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", other)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Lecturer, etag: Tag(preview))).StatusCode);
    }

    [Fact]
    public async Task Absence_Receives_Zero_Score_After_Release()
    {
        var s = await Setup();
        LearnAble.BE.Repositories.Entities.AppUser absent;
        await using (var setup = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var profile = await setup.StudentProfiles.Include(p => p.AppUser).FirstAsync(p => p.UserId != s.Student.UserId && p.AppUser.UniversityId == s.Student.UniversityId && p.AppUser.Status == LearnAble.BE.Repositories.Enums.UserStatus.Active);
            absent = profile.AppUser;
            setup.ExamEnrollments.Add(new ExamEnrollment { ExamScheduleId = s.ScheduleId, StudentId = absent.UserId });
            await setup.SaveChangesAsync();
        }
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        Assert.Equal(1, (await Data(preview)).GetProperty("absent").GetInt32());
        var beforeRelease = (await Data(preview)).GetProperty("results").GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("studentId").GetGuid() == absent.UserId);
        Assert.Equal(JsonValueKind.Null, beforeRelease.GetProperty("totalScore").ValueKind);
        await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview)));
        var result = await Data(await Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", absent));
        Assert.Equal("Absent", result.GetProperty("status").GetString());
        Assert.Equal(0m, result.GetProperty("totalScore").GetDecimal());
    }

    private sealed record ResultScope(Guid? UniversityId, bool IsSystemAdministrator = false) : IUniversityContext;

    [Fact]
    public async Task Repository_Guard_Also_Rejects_Released_Result_And_Roster_Mutations()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview)));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new ResultScope(s.Examiner.UniversityId)))
        {
            var result = await db.ExamResults.SingleAsync(r => r.AttemptId == s.AttemptId);
            result.TotalScore = 0;
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new ResultScope(s.Examiner.UniversityId)))
        {
            var enrollment = await db.ExamEnrollments.SingleAsync(e => e.ExamScheduleId == s.ScheduleId);
            enrollment.Status = LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus.Cancelled;
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
    }
}
