using System.Net;
using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresInvigilationSchedulingTests
{
    [PostgresExamFact]
    public async Task Creating_Linked_Schedules_And_Withdrawal_Serialize_Without_Partial_Allocation()
    {
        var options = PostgresNotificationTests.Options();
        using var factory = new AudioApiFactory(options);
        using var availability = new InvigilationAvailabilityApiTests(factory);
        using var bulk = new ExamScheduleBulkApiTests(factory);
        var scenario = await availability.Setup();
        var request = await availability.RegisteredRequest(scenario);
        var preview = await InvigilationAvailabilityApiTests.Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        var own = await availability.Own(scenario);
        await InvigilationAvailabilityApiTests.Data(own);
        // Exactly two candidates for two rooms: withdrawal always affects a required assignment.
        var results = await Task.WhenAll(
            bulk.Send("", scenario.Exam.Examiner, ExamScheduleBulkApiTests.Creation(request, preview.GetProperty("planHash").GetString()!)),
            availability.Select(scenario, [], tag: InvigilationAvailabilityApiTests.Tag(own)));
        Assert.Single(results, response => response.IsSuccessStatusCode);
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        await using var db = new LearnAbleDbContext(options);
        var created = results[0].IsSuccessStatusCode;
        Assert.Equal(created ? 2 : 0, await db.ExamSchedules.CountAsync(schedule => schedule.ExamSubjectId == request.ExamSubjectId));
        Assert.Equal(created, await db.InvigilationAvailabilities.AnyAsync(choice => choice.SlotId == scenario.SlotIds[0] && choice.LecturerId == scenario.Exam.Lecturers[0].UserId));
        Assert.Equal(created ? 1 : 0, await db.AuditLogs.CountAsync(audit => audit.EntityId == request.RequestId && audit.Action == "CreateExamSchedulesBulk"));
    }

    [PostgresExamFact]
    public async Task Linked_Bulk_Flush_Failure_Rolls_Back_Schedules_Seats_Assignments_And_Receipt()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var options = PostgresNotificationTests.Options(failure);
        using var factory = new AudioApiFactory(options);
        using var availability = new InvigilationAvailabilityApiTests(factory);
        using var bulk = new ExamScheduleBulkApiTests(factory);
        var scenario = await availability.Setup();
        var request = await availability.RegisteredRequest(scenario);
        var plan = await InvigilationAvailabilityApiTests.Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        var create = ExamScheduleBulkApiTests.Creation(request, plan.GetProperty("planHash").GetString()!);
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await bulk.Send("", scenario.Exam.Examiner, create)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamSchedules.AnyAsync(schedule => schedule.ExamSubjectId == request.ExamSubjectId));
            Assert.False(await db.ExamShifts.AnyAsync(shift => request.RoomIds.Contains(shift.ExamRoomId)));
            Assert.False(await db.ExamEnrollments.AnyAsync(enrollment => enrollment.ExamSchedule.ExamSubjectId == request.ExamSubjectId));
            Assert.False(await db.InvigilatorAssignments.AnyAsync(assignment => assignment.ExamSchedule.ExamSubjectId == request.ExamSubjectId));
            Assert.False(await db.AuditLogs.AnyAsync(audit => audit.EntityId == request.RequestId));
            Assert.Equal(2, await db.InvigilationAvailabilities.CountAsync(choice => choice.SlotId == scenario.SlotIds[0]));
        }
        // The same request can be retried because no creation receipt or resource reservation survived.
        await InvigilationAvailabilityApiTests.Data(await bulk.Send("", scenario.Exam.Examiner, create));
        await availability.Linked_Bulk_Allocation_Persists_Slot_And_Allows_Existing_Validation_And_Publication();
    }
}
