using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests
{
    private async Task<Scenario> PrepareEarlyClosedRelease()
    {
        var s = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.Include(item => item.ExamShift).SingleAsync(item => item.ExamScheduleId == s.ScheduleId);
            schedule.ExamShift.SharedExamSubjectId = schedule.ExamSubjectId;
            schedule.ExamShift.OpenedAt = schedule.OpenedAt;
            schedule.ExamShift.EndsAt = _clock.Now.AddHours(1);
            db.Add(new InvigilatorAssignment { ExamScheduleId = s.ScheduleId, LecturerId = s.Lecturer.UserId, AssignmentRole = InvigilatorRole.Chief });
            await db.SaveChangesAsync();
        }
        await Grade(s); await Assign(s); await ScoreEssay(s); await ConfirmMarking(s);
        return s;
    }

    [Fact]
    public async Task LastRoomEarlyCloseAllowsReviewThenReleaseWithoutChangingPlannedEnd()
    {
        var s = await PrepareEarlyClosedRelease();
        var path = $"/examschedules/{s.ScheduleId}/results";
        var open = await Data(await Send(HttpMethod.Get, path, s.Examiner));
        Assert.False(open.GetProperty("canApproveAndRelease").GetBoolean());
        Assert.Contains(open.GetProperty("approveAndReleaseBlockingReasons").EnumerateArray(), reason => reason.GetString() == "SHIFT_NOT_ENDED");

        await Data(await Send(HttpMethod.Post, $"/lecturer/exam-schedules/{s.ScheduleId}/close", s.Lecturer));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.Include(item => item.ExamShift).SingleAsync(item => item.ExamScheduleId == s.ScheduleId);
            Assert.Equal(ExamShiftStatus.Completed, schedule.ExamShift.Status);
            Assert.True(schedule.ExamShift.EndsAt > _clock.Now);
            Assert.Equal(ExamScheduleStatus.Closed, schedule.Status);
        }
        var preview = await Send(HttpMethod.Get, path, s.Examiner);
        var data = await Data(preview);
        Assert.Equal(1, data.GetProperty("unreviewed").GetInt32());
        Assert.False(data.GetProperty("canRelease").GetBoolean());
        Assert.True(data.GetProperty("canApproveAndRelease").GetBoolean());
        Assert.Empty(data.GetProperty("approveAndReleaseBlockingReasons").EnumerateArray());
        Assert.Equal("REVIEW_INCOMPLETE", Assert.Single(data.GetProperty("blockingReasons").EnumerateArray()).GetString());
        // Readiness for the combined UI must not permit bypassing review at the release endpoint.
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, path + "/release", s.Examiner, etag: Tag(preview))).StatusCode);
        await Review(s);
        preview = await Send(HttpMethod.Get, path, s.Examiner);
        Assert.True((await Data(preview)).GetProperty("canRelease").GetBoolean());
        await Data(await Send(HttpMethod.Post, path + "/release", s.Examiner, etag: Tag(preview)));
        var refreshed = await Data(await Send(HttpMethod.Get, path, s.Examiner));
        Assert.False(refreshed.GetProperty("canRelease").GetBoolean());
        Assert.False(refreshed.GetProperty("canApproveAndRelease").GetBoolean());
        var student = await Data(await Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student));
        Assert.Equal(5.5m, student.GetProperty("totalScore").GetDecimal());
    }

    [Fact]
    public async Task ReleaseWaitsForOtherRoomsEvenIfShiftIsAlreadyMarkedCompleted()
    {
        var s = await PrepareEarlyClosedRelease();
        Guid secondId;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var first = await db.ExamSchedules.Include(item => item.ExamShift).SingleAsync(item => item.ExamScheduleId == s.ScheduleId);
            var room = new ExamRoom { UniversityId = s.Examiner.UniversityId!.Value, RoomCode = Guid.NewGuid().ToString("N"), Name = "Second room" };
            var second = new ExamSchedule { ExamShiftId = first.ExamShiftId, ExamSubjectId = first.ExamSubjectId, RoomId = room.ExamRoomId,
                ExamPaperId = first.ExamPaperId, Status = ExamScheduleStatus.Open, OpenedAt = first.OpenedAt, OpenedBy = s.Lecturer.UserId,
                EntryOpensAt = first.EntryOpensAt, EntryClosesAt = first.EntryClosesAt };
            db.AddRange(room, second, new InvigilatorAssignment { ExamScheduleId = second.ExamScheduleId, LecturerId = s.Lecturer.UserId, AssignmentRole = InvigilatorRole.Chief });
            await db.SaveChangesAsync(); secondId = second.ExamScheduleId;
        }
        await Data(await Send(HttpMethod.Post, $"/lecturer/exam-schedules/{s.ScheduleId}/close", s.Lecturer));
        await Review(s);
        var path = $"/examschedules/{s.ScheduleId}/results";
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var first = await db.ExamSchedules.Include(item => item.ExamShift).SingleAsync(item => item.ExamScheduleId == s.ScheduleId);
            Assert.Equal(ExamShiftStatus.Planned, first.ExamShift.Status);
            // Examiner early-end persists Completed before its final room-closing phase.
            first.ExamShift.Status = ExamShiftStatus.Completed;
            await db.SaveChangesAsync();
        }
        var preview = await Send(HttpMethod.Get, path, s.Examiner);
        var blocked = await Data(preview);
        Assert.False(blocked.GetProperty("canApproveAndRelease").GetBoolean());
        Assert.Contains(blocked.GetProperty("blockingReasons").EnumerateArray(), reason => reason.GetString() == "SHIFT_NOT_ENDED");
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, path + "/release", s.Examiner, etag: Tag(preview))).StatusCode);
        await Data(await Send(HttpMethod.Post, $"/lecturer/exam-schedules/{secondId}/close", s.Lecturer));
        preview = await Send(HttpMethod.Get, path, s.Examiner);
        Assert.True((await Data(preview)).GetProperty("canRelease").GetBoolean());
        await Data(await Send(HttpMethod.Post, path + "/release", s.Examiner, etag: Tag(preview)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EarlyReleaseRequiresCompletedShiftAndClosingMetadata(bool missingClosingMetadata)
    {
        var s = await PrepareEarlyClosedRelease();
        await Data(await Send(HttpMethod.Post, $"/lecturer/exam-schedules/{s.ScheduleId}/close", s.Lecturer));
        await Review(s);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.Include(item => item.ExamShift).SingleAsync(item => item.ExamScheduleId == s.ScheduleId);
            if (missingClosingMetadata) { schedule.ClosedAt = null; }
            else { schedule.ExamShift.Status = ExamShiftStatus.Planned; }
            await db.SaveChangesAsync();
        }
        var path = $"/examschedules/{s.ScheduleId}/results";
        var preview = await Send(HttpMethod.Get, path, s.Examiner);
        var data = await Data(preview);
        Assert.False(data.GetProperty("canRelease").GetBoolean());
        Assert.False(data.GetProperty("canApproveAndRelease").GetBoolean());
        Assert.Contains(data.GetProperty("blockingReasons").EnumerateArray(), reason => reason.GetString() == "SHIFT_NOT_ENDED");
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, path + "/release", s.Examiner, etag: Tag(preview))).StatusCode);
    }

    [Theory]
    [InlineData("manual", "MANUAL_GRADING_INCOMPLETE")]
    [InlineData("confirmation", "MARKING_CONFIRMATION_INCOMPLETE")]
    [InlineData("integrity", "INTEGRITY_REVIEW_PENDING")]
    [InlineData("active", "ACTIVE_ATTEMPTS_REMAIN")]
    [InlineData("attendance", "ATTENDANCE_INCOMPLETE")]
    public async Task EarlyClosedShiftKeepsOtherReleaseSafeguards(string change, string expectedBlocker)
    {
        var s = await PrepareEarlyClosedRelease();
        await Data(await Send(HttpMethod.Post, $"/lecturer/exam-schedules/{s.ScheduleId}/close", s.Lecturer));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var result = await db.ExamResults.SingleAsync(item => item.AttemptId == s.AttemptId);
            if (change == "manual") { result.GradingStatus = ExamGradingStatus.NeedsManual; }
            if (change == "confirmation") { result.MarkingCompletedAt = null; result.MarkingCompletedBy = null; }
            if (change == "active") { (await db.ExamAttempts.FindAsync(s.AttemptId))!.Status = ExamAttemptStatus.Active; }
            if (change == "attendance") { (await db.ExamSchedules.FindAsync(s.ScheduleId))!.AttendancePolicyVersion = 1; }
            if (change == "integrity")
            { db.Add(new ExamAttemptIntegrityReview { AttemptId = s.AttemptId, UniversityId = s.Examiner.UniversityId!.Value, CreatedAt = _clock.Now, UpdatedAt = _clock.Now }); }
            await db.SaveChangesAsync();
        }
        var preview = await Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        var data = await Data(preview);
        Assert.False(data.GetProperty("canRelease").GetBoolean());
        Assert.False(data.GetProperty("canApproveAndRelease").GetBoolean());
        Assert.Contains(data.GetProperty("approveAndReleaseBlockingReasons").EnumerateArray(), reason => reason.GetString() == expectedBlocker);
        Assert.DoesNotContain(data.GetProperty("blockingReasons").EnumerateArray(), reason => reason.GetString() == "SHIFT_NOT_ENDED");
        if (change != "attendance")
        { Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: Tag(preview))).StatusCode); }
    }
}
