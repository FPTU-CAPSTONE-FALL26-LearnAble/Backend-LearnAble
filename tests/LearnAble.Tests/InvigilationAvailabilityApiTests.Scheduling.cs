using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class InvigilationAvailabilityApiTests
{
    internal async Task<BulkExamScheduleRequest> RegisteredRequest(Scenario scenario)
    {
        var lecturers = scenario.Exam.Lecturers.Take(2).ToList();
        foreach (var lecturer in lecturers)
        {
            await Data(await Select(scenario, [scenario.SlotIds[0]], lecturer));
        }
        return scenario.Exam.Request with
        {
            InvigilationSlotId = scenario.SlotIds[0],
            LecturerIds = lecturers.Select(lecturer => lecturer.UserId).ToList()
        };
    }

    [Fact]
    public async Task Linked_Bulk_Allocation_Persists_Slot_And_Allows_Existing_Validation_And_Publication()
    {
        var scenario = await Setup();
        var request = await RegisteredRequest(scenario);
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var plan = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        Assert.True(plan.GetProperty("isValid").GetBoolean(), plan.ToString());
        var created = await Data(await bulk.Send("", scenario.Exam.Examiner,
            ExamScheduleBulkApiTests.Creation(request, plan.GetProperty("planHash").GetString()!)));
        foreach (var item in created.GetProperty("schedules").EnumerateArray())
        {
            var id = item.GetProperty("examScheduleId").GetGuid();
            var schedule = await Data(await Send(HttpMethod.Get, $"/examschedules/{id}", scenario.Exam.Examiner));
            Assert.Equal(request.InvigilationSlotId, schedule.GetProperty("invigilationSlotId").GetGuid());
            var validation = await Data(await Send(HttpMethod.Get, $"/examschedules/{id}/validation", scenario.Exam.Examiner));
            Assert.True(validation.GetProperty("isValid").GetBoolean(), validation.ToString());
            await Data(await Send(HttpMethod.Patch, $"/examschedules/{id}/publish", scenario.Exam.Examiner));
        }
        Assert.Equal(HttpStatusCode.Conflict, (await Select(scenario, [])).StatusCode);
    }

    [Fact]
    public async Task Withdraw_And_Reregister_After_Preview_Requires_A_New_Plan_Even_If_Allocation_Is_Identical()
    {
        var scenario = await Setup();
        var request = await RegisteredRequest(scenario);
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var before = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        var oldHash = before.GetProperty("planHash").GetString()!;
        await Data(await Select(scenario, []));
        var invalid = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        Assert.False(invalid.GetProperty("isValid").GetBoolean());
        Assert.Contains(invalid.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "LECTURER_NOT_AVAILABLE");
        Assert.Equal(HttpStatusCode.Conflict, (await bulk.Send("", scenario.Exam.Examiner, ExamScheduleBulkApiTests.Creation(request, oldHash))).StatusCode);
        await Data(await Select(scenario, [scenario.SlotIds[0]]));
        var stale = await bulk.Send("", scenario.Exam.Examiner, ExamScheduleBulkApiTests.Creation(request, oldHash));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("PLAN_CHANGED", await stale.Content.ReadAsStringAsync());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamSchedules.AnyAsync(schedule => schedule.ExamSubjectId == request.ExamSubjectId));
    }

    [Fact]
    public async Task Linked_Schedule_Rejects_Unregistered_Replacement_And_Remains_Reserved_When_All_Invigilators_Are_Removed()
    {
        var scenario = await Setup();
        var request = await RegisteredRequest(scenario);
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var plan = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        var created = await Data(await bulk.Send("", scenario.Exam.Examiner,
            ExamScheduleBulkApiTests.Creation(request, plan.GetProperty("planHash").GetString()!)));
        var item = created.GetProperty("schedules")[0];
        var id = item.GetProperty("examScheduleId").GetGuid();
        var replacement = scenario.Exam.Lecturers[2];
        var body = new { invigilators = new[] { new { lecturerId = replacement.UserId, assignmentRole = "Chief" } } };
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/examschedules/{id}/invigilators", scenario.Exam.Examiner, body)).StatusCode);
        await Data(await Select(scenario, [scenario.SlotIds[0]], replacement));
        await Data(await Send(HttpMethod.Put, $"/examschedules/{id}/invigilators", scenario.Exam.Examiner, body));
        Assert.Equal(HttpStatusCode.Conflict, (await Select(scenario, [], replacement)).StatusCode);
        await Data(await Send(HttpMethod.Put, $"/examschedules/{id}/invigilators", scenario.Exam.Examiner, new { invigilators = Array.Empty<object>() }));
        await Data(await Select(scenario, [], replacement));
        var validation = await Data(await Send(HttpMethod.Get, $"/examschedules/{id}/validation", scenario.Exam.Examiner));
        Assert.False(validation.GetProperty("isValid").GetBoolean());
        foreach (var schedule in created.GetProperty("schedules").EnumerateArray())
        {
            var scheduleId = schedule.GetProperty("examScheduleId").GetGuid();
            await Data(await Send(HttpMethod.Put, $"/examschedules/{scheduleId}/invigilators", scenario.Exam.Examiner, new { invigilators = Array.Empty<object>() }));
        }
        // A linked Draft still needs the registration period, even with no current invigilators.
        var period = await Send(HttpMethod.Get, $"/invigilation-periods/{scenario.PeriodId}", scenario.Exam.Examiner);
        await Data(period);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/invigilation-periods/{scenario.PeriodId}/cancel", scenario.Exam.Examiner, tag: Tag(period))).StatusCode);
        // Moving to the afternoon is within the semester, but outside the linked morning availability slot.
        var shift = await Data(await Send(HttpMethod.Post, "/examshifts", scenario.Exam.Examiner, new
        {
            examRoomId = item.GetProperty("roomId").GetGuid(), name = "Afternoon",
            startsAt = request.StartsAt.AddHours(4), endsAt = request.EndsAt.AddHours(4)
        }));
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/examschedules/{id}", scenario.Exam.Examiner, new
        {
            request.ExamSubjectId, examShiftId = shift.GetProperty("examShiftId").GetGuid(),
            entryOpensAt = request.EntryOpensAt.AddHours(4), entryClosesAt = request.EntryClosesAt.AddHours(4)
        })).StatusCode);
        var unchanged = await Data(await Send(HttpMethod.Get, $"/examschedules/{id}", scenario.Exam.Examiner));
        Assert.Equal(item.GetProperty("examShiftId").GetGuid(), unchanged.GetProperty("examShiftId").GetGuid());
        foreach (var schedule in created.GetProperty("schedules").EnumerateArray())
            await Data(await Send(HttpMethod.Patch, $"/examschedules/{schedule.GetProperty("examScheduleId").GetGuid()}/cancel", scenario.Exam.Examiner));
        period = await Send(HttpMethod.Get, $"/invigilation-periods/{scenario.PeriodId}", scenario.Exam.Examiner);
        await Data(period);
        await Data(await Send(HttpMethod.Post, $"/invigilation-periods/{scenario.PeriodId}/cancel", scenario.Exam.Examiner, tag: Tag(period)));
    }

    [Fact]
    public async Task Closed_Registration_Can_Be_Used_But_Cancelled_Draft_And_Mismatched_Slots_Cannot()
    {
        var scenario = await Setup();
        var request = await RegisteredRequest(scenario);
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var outside = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request with { InvigilationSlotId = scenario.SlotIds[1] }));
        Assert.Contains(outside.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "OUTSIDE_AVAILABILITY_SLOT");
        var other = await Setup(false);
        var mismatch = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request with { InvigilationSlotId = other.SlotIds[0] }));
        foreach (var code in new[] { "PERIOD_NOT_USABLE", "AVAILABILITY_SEMESTER_MISMATCH" })
            Assert.Contains(mismatch.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == code);
        Assert.Equal(HttpStatusCode.NotFound, (await bulk.Send("/preview", scenario.Exam.Examiner, request with { InvigilationSlotId = Guid.NewGuid() })).StatusCode);
        var period = await Send(HttpMethod.Get, $"/invigilation-periods/{scenario.PeriodId}", scenario.Exam.Examiner);
        await Data(period);
        var closed = await Send(HttpMethod.Post, $"/invigilation-periods/{scenario.PeriodId}/close", scenario.Exam.Examiner, tag: Tag(period));
        await Data(closed);
        var valid = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        Assert.True(valid.GetProperty("isValid").GetBoolean(), valid.ToString());
        await Data(await Send(HttpMethod.Post, $"/invigilation-periods/{scenario.PeriodId}/cancel", scenario.Exam.Examiner, tag: Tag(closed)));
        var cancelled = await Data(await bulk.Send("/preview", scenario.Exam.Examiner, request));
        Assert.Contains(cancelled.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "PERIOD_NOT_USABLE");
    }

    // The public service contract before availability integration (patch 04).
    private sealed record LegacyBulkRequest(Guid RequestId, Guid ExamSubjectId, string Name,
        DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset EntryOpensAt, DateTimeOffset EntryClosesAt,
        List<Guid> RoomIds, List<ExamEnrollmentSelection> Students, List<Guid> LecturerIds, int InvigilatorsPerRoom);

    [Fact]
    public async Task Unlinked_Bulk_Request_Keeps_Preexisting_Receipt_Hash_Encoding()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        var request = scenario.Request with
        {
            RoomIds = scenario.Request.RoomIds.Order().ToList(),
            Students = scenario.Request.Students.OrderBy(student => student.StudentId).ToList(),
            LecturerIds = scenario.Request.LecturerIds.Order().ToList()
        };
        var legacy = new LegacyBulkRequest(request.RequestId, request.ExamSubjectId, request.Name,
            request.StartsAt, request.EndsAt, request.EntryOpensAt, request.EntryClosesAt,
            request.RoomIds, request.Students, request.LecturerIds, request.InvigilatorsPerRoom);
        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(legacy, ExamScheduleBulkApiTests.Json)))).ToLowerInvariant();
        var plan = await Data(await bulk.Send("/preview", scenario.Examiner, request));
        await Data(await bulk.Send("", scenario.Examiner, ExamScheduleBulkApiTests.Creation(request, plan.GetProperty("planHash").GetString()!)));
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var receipt = await db.AuditLogs.SingleAsync(audit => audit.EntityId == request.RequestId && audit.Action == "CreateExamSchedulesBulk");
        Assert.Equal(expected, JsonDocument.Parse(receipt.Changes).RootElement.GetProperty("requestHash").GetString());
        Assert.All(await db.ExamSchedules.Where(schedule => schedule.ExamSubjectId == request.ExamSubjectId).ToListAsync(), schedule => Assert.Null(schedule.InvigilationSlotId));
    }
}
