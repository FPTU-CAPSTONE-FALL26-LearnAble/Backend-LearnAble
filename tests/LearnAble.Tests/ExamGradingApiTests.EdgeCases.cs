using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests
{
    [Fact]
    public async Task Touching_Gradebook_Revision_Does_Not_Attach_Duplicate_Subject()
    {
        var s = await Setup();
        Guid revision;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var repository = new ExamResultRepository(db);
            var schedule = await repository.GetScheduleAsync(s.ScheduleId, default);
            Assert.NotNull(schedule);
            await db.ExamSubjects.SingleAsync(subject => subject.ExamSubjectId == schedule.ExamSubjectId);

            repository.TouchSchedule(schedule);
            revision = schedule.ResultsRevision;
            await repository.SaveAsync(default);
        }

        await using var verify = new LearnAbleDbContext(_factory.DatabaseOptions);
        var saved = await verify.ExamSchedules.SingleAsync(schedule => schedule.ExamScheduleId == s.ScheduleId);
        Assert.Equal(revision, saved.ResultsRevision);
        Assert.Null(saved.ResultsReleasedAt);
    }

    [Fact]
    public async Task Expired_Active_Attempt_Is_Finalized_Before_Grading()
    {
        var s = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var attempt = await db.ExamAttempts.SingleAsync(a => a.AttemptId == s.AttemptId);
            attempt.Status = ExamAttemptStatus.Active;
            attempt.SubmittedAt = attempt.FinalizedAt = null;
            attempt.SubmissionReason = null;
            attempt.ReceiptId = null;
            attempt.ReceiptJson = null;
            await db.SaveChangesAsync();
        }
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        var response = await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: Tag(preview));
        Assert.Equal(1, (await Data(response)).GetProperty("finalizedExpired").GetInt32());
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        var finalized = await check.ExamAttempts.SingleAsync(a => a.AttemptId == s.AttemptId);
        Assert.Equal(ExamAttemptStatus.Submitted, finalized.Status);
        Assert.Equal(ExamSubmissionReason.Deadline, finalized.SubmissionReason);
        Assert.NotNull(finalized.ReceiptJson);
    }

    [Fact]
    public async Task Changed_Stored_Essay_Input_Cannot_Keep_An_Old_Manual_Score()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var answer = await db.AttemptAnswers.SingleAsync(a => a.AttemptId == s.AttemptId && a.ExamQuestionId == s.EssayId);
            answer.AnswerPayload = answer.AnswerPayload.Replace("Student essay answer", "Corrected legacy essay text");
            await db.SaveChangesAsync();
        }
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: Tag(preview)));
        var result = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.Equal("NeedsManual", result.GetProperty("gradingStatus").GetString());
    }

    [Fact]
    public async Task Foreign_Actors_And_NonLecturer_Assignees_Are_Rejected()
    {
        var s = await Setup();
        await Grade(s);
        var assignment = await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner,
            new { lecturerId = s.Examiner.UserId }, Tag(assignment))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreignSchool = await db.Universities.FirstAsync(u => u.UniversityId != s.Examiner.UniversityId);
        var foreign = new AppUser { UniversityId = foreignSchool.UniversityId, Role = UserRole.Examiner,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(foreign);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", foreign)).StatusCode);
    }

    [Fact]
    public async Task Essay_Bounds_Missing_Precondition_And_Wrong_Question_Are_Rejected()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        var detail = await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { feedback = "Score omitted" }, Tag(detail))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 3 }, Tag(detail))).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{Guid.NewGuid()}", s.Lecturer, new { score = 1 }, Tag(detail))).StatusCode);
    }
}
