using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests
{
    internal async Task<Guid> AddBulkAttempt(Scenario scenario, ExamAttemptStatus status = ExamAttemptStatus.Submitted, bool hasEssay = true)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var profile = await db.StudentProfiles.SingleAsync(student => student.UserId == scenario.Student.UserId);
        var student = new AppUser { UniversityId = scenario.Student.UniversityId, Role = UserRole.Student, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = "Another student" };
        var enrollment = new ExamEnrollment { ExamScheduleId = scenario.ScheduleId, StudentId = student.UserId };
        var original = await db.ExamAttempts.AsNoTracking().SingleAsync(attempt => attempt.AttemptId == scenario.AttemptId);
        var submitted = status == ExamAttemptStatus.Submitted;
        var attempt = new ExamAttempt { EnrollmentId = enrollment.EnrollmentId, ExamPaperId = original.ExamPaperId,
            PaperVersion = original.PaperVersion, Status = status, StartedAt = original.StartedAt, DeadlineAt = original.DeadlineAt,
            ShiftEndsAt = original.ShiftEndsAt, DurationMinutes = original.DurationMinutes,
            SubmissionReason = submitted ? ExamSubmissionReason.Student : null,
            SubmittedAt = submitted ? original.SubmittedAt : null, FinalizedAt = submitted ? original.FinalizedAt : null,
            ReceiptId = submitted ? Guid.NewGuid() : null, ReceiptJson = submitted ? original.ReceiptJson : null };
        db.AddRange(student, new StudentProfile { UserId = student.UserId, MajorId = profile.MajorId,
            CurriculumId = profile.CurriculumId, IntakeYear = profile.IntakeYear }, enrollment, attempt);
        foreach (var question in await db.AttemptQuestionSnapshots.AsNoTracking().Where(question => question.AttemptId == scenario.AttemptId).ToListAsync())
        {
            if (!hasEssay && question.QuestionType == QuestionType.Essay)
            {
                continue;
            }
            db.Add(new AttemptQuestionSnapshot { AttemptId = attempt.AttemptId, ExamQuestionId = question.ExamQuestionId,
                Position = question.Position, QuestionType = question.QuestionType, ContentSnapshot = question.ContentSnapshot,
                OptionOrder = question.OptionOrder, MaxScore = question.MaxScore });
        }
        await db.SaveChangesAsync();
        return attempt.AttemptId;
    }

    internal async Task<HttpResponseMessage> BulkAssign(Scenario scenario, object body, string? etag = null)
    {
        if (etag is null)
        {
            var preview = await Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
            await Data(preview);
            etag = Tag(preview);
        }
        return await Send(HttpMethod.Put, $"/examschedules/{scenario.ScheduleId}/grading-assignments", scenario.Examiner, body, etag);
    }

    [Fact]
    public async Task Bulk_Assigns_Only_Submitted_Essays_In_One_Schedule_And_Replay_Is_Unchanged()
    {
        var s = await Setup();
        var second = await AddBulkAttempt(s);
        await AddBulkAttempt(s, ExamAttemptStatus.Active);
        await AddBulkAttempt(s, ExamAttemptStatus.Cancelled);
        await AddBulkAttempt(s, hasEssay: false);
        var outside = await Setup();
        var result = await Data(await BulkAssign(s, new { lecturerId = s.Lecturer.UserId }));
        Assert.Equal(2, result.GetProperty("eligibleAttempts").GetInt32());
        Assert.Equal(2, result.GetProperty("assignedCount").GetInt32());
        var again = await Data(await BulkAssign(s, new { lecturerId = s.Lecturer.UserId }));
        Assert.Equal(0, again.GetProperty("assignedCount").GetInt32());
        Assert.Equal(2, again.GetProperty("unchangedCount").GetInt32());
        Assert.Equal(result.GetProperty("revision").GetString(), again.GetProperty("revision").GetString());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var assigned = await db.ExamGradingAssignments.Where(a => a.Attempt.Enrollment.ExamScheduleId == s.ScheduleId).ToListAsync();
        Assert.Equal(2, assigned.Count);
        Assert.All(assigned, a => Assert.Equal(s.Lecturer.UserId, a.LecturerId));
        Assert.Contains(assigned, a => a.AttemptId == second);
        Assert.False(await db.ExamGradingAssignments.AnyAsync(a => a.AttemptId == outside.AttemptId));
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "BulkAssignEssayGrader" && a.EntityId == s.ScheduleId));
        Assert.Equal(2, await db.AuditLogs.CountAsync(a => a.Action == "AssignEssayGrader" && (a.EntityId == s.AttemptId || a.EntityId == second)));
        // The existing per-attempt API remains available for exceptions after bulk assignment.
        await Assign(s, s.OtherLecturer, "Individual exception");
        var assignment = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner));
        Assert.Equal(s.OtherLecturer.UserId, assignment.GetProperty("lecturerId").GetGuid());
    }

    [Fact]
    public async Task Default_Bulk_Preserves_Existing_Grader_Score_Review_And_Assigns_New_Submissions()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        var original = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        var newAttempt = await AddBulkAttempt(s);
        var result = await Data(await BulkAssign(s, new { lecturerId = s.OtherLecturer.UserId }));
        Assert.Equal(1, result.GetProperty("assignedCount").GetInt32());
        Assert.Equal(1, result.GetProperty("unchangedCount").GetInt32());
        Assert.Equal(0, result.GetProperty("reviewResetCount").GetInt32());
        var unchanged = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.Equal(original.GetProperty("reviewedAt").GetString(), unchanged.GetProperty("reviewedAt").GetString());
        Assert.Equal(original.GetProperty("revision").GetString(), unchanged.GetProperty("revision").GetString());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(s.OtherLecturer.UserId, (await db.ExamGradingAssignments.SingleAsync(a => a.AttemptId == newAttempt)).LecturerId);
    }

    [Fact]
    public async Task Overwrite_Requires_Reason_Preserves_Grades_And_Revokes_Old_Marker()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        var newAttempt = await AddBulkAttempt(s);
        var request = new { lecturerId = s.OtherLecturer.UserId, overwriteExisting = true };
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAssign(s, request)).StatusCode);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.False(await db.ExamGradingAssignments.AnyAsync(a => a.AttemptId == newAttempt));
            Assert.NotNull((await db.ExamResults.SingleAsync(a => a.AttemptId == s.AttemptId)).ReviewedAt);
        }
        var changed = await Data(await BulkAssign(s, new { lecturerId = s.OtherLecturer.UserId, overwriteExisting = true, note = "Replacement marker" }));
        Assert.Equal(1, changed.GetProperty("assignedCount").GetInt32());
        Assert.Equal(1, changed.GetProperty("reassignedCount").GetInt32());
        Assert.Equal(1, changed.GetProperty("reviewResetCount").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer)).StatusCode);
        var detail = await Data(await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.OtherLecturer));
        Assert.Equal(5.5m, detail.GetProperty("totalScore").GetDecimal());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var grade = await db.ExamQuestionResults.SingleAsync(q => q.AttemptId == s.AttemptId && q.ExamQuestionId == s.EssayId);
            Assert.Equal(s.Lecturer.UserId, grade.GradedBy);
            Assert.Equal(1.5m, grade.Score);
            Assert.Null((await db.ExamResults.SingleAsync(a => a.AttemptId == s.AttemptId)).ReviewedAt);
            Assert.Null((await db.ExamResults.SingleAsync(a => a.AttemptId == s.AttemptId)).MarkingCompletedAt);
        }
        var replay = await Data(await BulkAssign(s, new { lecturerId = s.OtherLecturer.UserId, overwriteExisting = true }));
        Assert.Equal(0, replay.GetProperty("reassignedCount").GetInt32());
    }

    [Fact]
    public async Task Bulk_Requires_Valid_Current_ETag_And_Valid_Request()
    {
        var s = await Setup();
        var path = $"/examschedules/{s.ScheduleId}/grading-assignments";
        var body = new { lecturerId = s.Lecturer.UserId };
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, path, s.Examiner, body)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, path, s.Examiner, body, "invalid")).StatusCode);
        var before = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await BulkAssign(s, body);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await BulkAssign(s, body, Tag(before))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAssign(s, new { note = "No Lecturer" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAssign(s, new { lecturerId = s.Lecturer.UserId, note = new string('x', 4001) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAssign(s, new { lecturerId = s.Lecturer.UserId, attemptIds = new[] { s.AttemptId } })).StatusCode);
    }

    [Fact]
    public async Task Bulk_Rejects_Foreign_Actors_And_Invalid_Grader_Profiles()
    {
        var s = await Setup();
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        var path = $"/examschedules/{s.ScheduleId}/grading-assignments";
        foreach (var user in new[] { s.Student, s.Lecturer })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, path, user, new { lecturerId = s.Lecturer.UserId }, Tag(preview))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await BulkAssign(s, new { lecturerId = s.Examiner.UserId })).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreignSchool = await db.Universities.FirstAsync(u => u.UniversityId != s.Examiner.UniversityId);
        AppUser User(Guid school, UserRole role) => new() { UniversityId = school, Role = role, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = role.ToString() };
        var foreign = User(foreignSchool.UniversityId, UserRole.Examiner);
        var foreignLecturer = User(foreignSchool.UniversityId, UserRole.Lecturer);
        var noProfile = User(s.Examiner.UniversityId!.Value, UserRole.Lecturer);
        db.AddRange(foreign, foreignLecturer, noProfile, new LecturerProfile { UserId = foreignLecturer.UserId });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, path, foreign, new { lecturerId = foreignLecturer.UserId }, Tag(preview))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await BulkAssign(s, new { lecturerId = foreignLecturer.UserId })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await BulkAssign(s, new { lecturerId = noProfile.UserId })).StatusCode);
        var inactive = await db.AppUsers.SingleAsync(u => u.UserId == s.OtherLecturer.UserId);
        inactive.Status = UserStatus.Inactive;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await BulkAssign(s, new { lecturerId = s.OtherLecturer.UserId })).StatusCode);
    }

    [Fact]
    public async Task Bulk_Is_Blocked_After_Release_Or_Cancellation_And_Empty_Batch_Is_Unchanged()
    {
        var s = await Setup();
        await Grade(s);
        await Assign(s);
        await ScoreEssay(s);
        await Review(s);
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await Data(await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview)));
        Assert.Equal(HttpStatusCode.Conflict, (await BulkAssign(s, new { lecturerId = s.Lecturer.UserId })).StatusCode);
        var other = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.ExamAttempts.SingleAsync(a => a.AttemptId == other.AttemptId)).Status = ExamAttemptStatus.Cancelled;
            await db.SaveChangesAsync();
        }
        var empty = await Data(await BulkAssign(other, new { lecturerId = other.Lecturer.UserId }));
        Assert.Equal(0, empty.GetProperty("eligibleAttempts").GetInt32());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.ExamSchedules.SingleAsync(a => a.ExamScheduleId == other.ScheduleId)).Status = ExamScheduleStatus.Cancelled;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await BulkAssign(other, new { lecturerId = other.Lecturer.UserId })).StatusCode);
    }
}
