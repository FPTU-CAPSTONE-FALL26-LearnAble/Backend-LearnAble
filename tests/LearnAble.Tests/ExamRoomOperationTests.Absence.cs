using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed partial class ExamRoomOperationTests
{
    private async Task<string> AttendanceTagAsync(Scenario scenario)
    {
        var students = await DataAsync(await SendAsync(HttpMethod.Get, $"/lecturer/exam-schedules/{scenario.ScheduleId}/students", scenario.Chief));
        return students.GetProperty("items").EnumerateArray().Single(student => student.GetProperty("enrollmentId").GetGuid() == scenario.EnrollmentId).GetProperty("eTag").GetString()!;
    }

    [Fact]
    public async Task AbsenceBlocksEntryAndCheckIn_AndUndoRestoresOnlyNotCheckedIn()
    {
        var scenario = await SetupAsync();
        var operationId = Guid.NewGuid();
        var tag = await AttendanceTagAsync(scenario);
        var body = new
        {
            operationId,
            note = "Không có mặt"
        };
        var markedResponse = await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Assistant, body, tag);
        var marked = await DataAsync(markedResponse);
        Assert.Equal("Absent", marked.GetProperty("attendanceStatus").GetString());
        Assert.Equal(scenario.Assistant.UserId, marked.GetProperty("absentBy").GetGuid());
        Assert.False(marked.GetProperty("absenceRecordedAutomatically").GetBoolean());
        var currentTag = marked.GetProperty("eTag").GetString()!;
        Assert.NotEqual(tag, currentTag);
        Assert.Equal(currentTag, markedResponse.Headers.ETag!.ToString());
        var state = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("Absent", state.GetProperty("state").GetString());
        Assert.False(state.GetProperty("canEnterWaitingRoom").GetBoolean());
        Assert.False(state.GetProperty("canStartExam").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post, $"/me/exam-schedules/{scenario.ScheduleId}/attempt", scenario.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, AttendancePath(scenario, "check-in"), scenario.Chief)).StatusCode);
        var replay = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Assistant, body, tag));
        Assert.True(replay.GetProperty("replayed").GetBoolean());
        Assert.Equal(currentTag, replay.GetProperty("eTag").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(HttpMethod.Post, AttendancePath(scenario, "absence/undo"), scenario.Chief, new { operationId = Guid.NewGuid() }, tag)).StatusCode);
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        var undone = await DataAsync(await SendAsync(HttpMethod.Post, AttendancePath(scenario, "absence/undo"), scenario.Chief, new { operationId = Guid.NewGuid(), note = "Bấm nhầm" }, currentTag));
        Assert.Equal("NotCheckedIn", undone.GetProperty("attendanceStatus").GetString());
        Assert.Equal(JsonValueKind.Null, undone.GetProperty("absentAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, undone.GetProperty("checkedInAt").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief)).StatusCode);
        var retriedAfterUndo = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Assistant, body, tag));
        Assert.Equal("NotCheckedIn", retriedAfterUndo.GetProperty("attendanceStatus").GetString());
        await using var database = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var events = await database.Set<ExamAttendanceEvent>().Where(attendanceEvent => attendanceEvent.EnrollmentId == scenario.EnrollmentId).OrderBy(attendanceEvent => attendanceEvent.Action).ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Equal(new[] { "MarkAbsent", "UndoAbsence" }, events.Select(attendanceEvent => attendanceEvent.Action));
        Assert.All(events, attendanceEvent => Assert.NotNull(attendanceEvent.ActorId));
        Assert.All(events, attendanceEvent => Assert.Equal(_clock.Now, attendanceEvent.RecordedAt));
        Assert.False(await database.ExamAttempts.AnyAsync(attempt => attempt.EnrollmentId == scenario.EnrollmentId));
    }

    [Fact]
    public async Task AbsenceRequiresAssignedLecturerValidBodyAndIfMatch()
    {
        var scenario = await SetupAsync();
        var tag = await AttendanceTagAsync(scenario);
        var body = new
        {
            operationId = Guid.NewGuid()
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Outsider, body, tag)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Examiner, body, tag)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Chief, body)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Chief, body, "\"invalid\"")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Chief, new { operationId = Guid.Empty }, tag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Chief, new { operationId = Guid.NewGuid(), note = new string ('x', 501) }, tag)).StatusCode);
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Chief, body, await AttendanceTagAsync(scenario))).StatusCode);
    }

    [Fact]
    public async Task AbsenceUndoAndMarkAreLockedAtExactShiftEnd()
    {
        var scenario = await SetupAsync();
        var absent = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "absence"), scenario.Chief, new { operationId = Guid.NewGuid() }, await AttendanceTagAsync(scenario)));
        _clock.Now = scenario.Start.AddHours(2);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post, AttendancePath(scenario, "absence/undo"), scenario.Chief, new { operationId = Guid.NewGuid() }, absent.GetProperty("eTag").GetString())).StatusCode);
        var otherPath = $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{scenario.OtherEnrollmentId}/absence";
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, otherPath, scenario.Chief, new { operationId = Guid.NewGuid() }, LearnAble.BE.API.Models.Common.ETagHelper.Create(scenario.OtherEnrollmentId, 0))).StatusCode);
    }

    [Fact]
    public async Task FinalizationMarksOnlyUncheckedStudents_AndGradebookShowsVangWithoutZeroScore()
    {
        var scenario = await SetupAsync();
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        await using (var database = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await database.ExamSchedules.SingleAsync(item => item.ExamScheduleId == scenario.ScheduleId);
            schedule.AttendancePolicyVersion = 1;
            await database.SaveChangesAsync();
        }

        await using var repository = new ExamAttendanceFinalizationRepository(_baseFactory.DatabaseOptions);
        var service = new ExamAttendanceFinalizationService(repository, _clock, NullLogger<ExamAttendanceFinalizationService>.Instance);
        await service.FinalizeAsync(scenario.ScheduleId, default);
        await using (var beforeEnd = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            Assert.Null((await beforeEnd.ExamSchedules.FindAsync(scenario.ScheduleId))!.AttendanceFinalizedAt);
        }

        _clock.Now = scenario.Start.AddHours(2);
        await service.FinalizeAsync(scenario.ScheduleId, default);
        await service.FinalizeAsync(scenario.ScheduleId, default);
        await using var verification = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var present = await verification.StudentExamSheets.SingleAsync(sheet => sheet.EnrollmentId == scenario.EnrollmentId);
        var absent = await verification.StudentExamSheets.SingleAsync(sheet => sheet.EnrollmentId == scenario.OtherEnrollmentId);
        Assert.Equal(ExamAttendanceStatus.Present, present.AttendanceStatus);
        Assert.Equal(ExamAttendanceStatus.Absent, absent.AttendanceStatus);
        Assert.True(absent.AbsenceRecordedAutomatically);
        Assert.Null(absent.AbsentBy);
        Assert.Equal(_clock.Now, absent.AbsentAt);
        var attendanceEvent = Assert.Single(await verification.Set<ExamAttendanceEvent>().Where(item => item.EnrollmentId == scenario.OtherEnrollmentId).ToListAsync());
        Assert.Null(attendanceEvent.ActorId);
        Assert.Equal("AutoMarkAbsent", attendanceEvent.Action);
        var gradebook = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner));
        Assert.Equal(1, gradebook.GetProperty("absent").GetInt32());
        var rows = gradebook.GetProperty("results").GetProperty("items").EnumerateArray().ToList();
        var absentRow = rows.Single(row => row.GetProperty("enrollmentId").GetGuid() == scenario.OtherEnrollmentId);
        var presentRow = rows.Single(row => row.GetProperty("enrollmentId").GetGuid() == scenario.EnrollmentId);
        Assert.Equal("Vắng", absentRow.GetProperty("participationLabel").GetString());
        Assert.Equal("Absent", absentRow.GetProperty("participationStatus").GetString());
        Assert.Equal(JsonValueKind.Null, absentRow.GetProperty("totalScore").ValueKind);
        Assert.Equal("NotStarted", presentRow.GetProperty("participationStatus").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinalizationPreservesLegacyHistoryAndReleasedSchedules(bool released)
    {
        var legacy = await SetupAsync(released ? ExamScheduleStatus.Open : ExamScheduleStatus.Published);
        _clock.Now = legacy.Start.AddHours(3);
        if (released)
        {
            await using var setup = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
            var schedule = await setup.ExamSchedules.SingleAsync(item => item.ExamScheduleId == legacy.ScheduleId);
            schedule.AttendancePolicyVersion = 1;
            schedule.ResultsReleasedAt = _clock.Now;
            schedule.ResultsReleasedBy = legacy.Examiner.UserId;
            await setup.SaveChangesAsync();
        }

        await using var repository = new ExamAttendanceFinalizationRepository(_baseFactory.DatabaseOptions);
        var service = new ExamAttendanceFinalizationService(repository, _clock, NullLogger<ExamAttendanceFinalizationService>.Instance);
        await service.FinalizeAsync(legacy.ScheduleId, default);
        await using var database = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Equal(ExamAttendanceStatus.NotCheckedIn, (await database.StudentExamSheets.SingleAsync(sheet => sheet.EnrollmentId == legacy.EnrollmentId)).AttendanceStatus);
        Assert.Null((await database.ExamSchedules.FindAsync(legacy.ScheduleId))!.AttendanceFinalizedAt);
        Assert.Empty(await database.Set<ExamAttendanceEvent>().Where(item => item.EnrollmentId == legacy.EnrollmentId).ToListAsync());
    }

    [Fact]
    public async Task ReleasingResultsFinalizesAttendanceEvenBeforeTheNextWorkerPass()
    {
        var scenario = await SetupAsync();
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        await using (var setup = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await setup.ExamSchedules.SingleAsync(item => item.ExamScheduleId == scenario.ScheduleId);
            schedule.AttendancePolicyVersion = 1;
            await setup.SaveChangesAsync();
        }
        _clock.Now = scenario.Start.AddHours(2);
        var gradebookPath = $"/examschedules/{scenario.ScheduleId}/results";
        var gradebookResponse = await SendAsync(HttpMethod.Get, gradebookPath, scenario.Examiner);
        var gradebook = await DataAsync(gradebookResponse);
        Assert.Contains("ATTENDANCE_INCOMPLETE", gradebook.GetProperty("blockingReasons").EnumerateArray()
            .Select(reason => reason.GetString()));
        await DataAsync(await SendAsync(HttpMethod.Post, gradebookPath + "/release", scenario.Examiner,
            ifMatch: gradebookResponse.Headers.ETag!.ToString()));
        var studentResult = await DataAsync(await SendAsync(HttpMethod.Get,
            $"/me/exam-schedules/{scenario.ScheduleId}/result", scenario.Student));
        Assert.Equal("Absent", studentResult.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, studentResult.GetProperty("totalScore").ValueKind);
        await using var verification = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.NotNull((await verification.ExamSchedules.FindAsync(scenario.ScheduleId))!.AttendanceFinalizedAt);
        Assert.Equal(2, await verification.Set<ExamAttendanceEvent>()
            .CountAsync(item => item.Enrollment.ExamScheduleId == scenario.ScheduleId));
    }
}
