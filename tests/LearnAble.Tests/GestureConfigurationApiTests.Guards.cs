using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class GestureConfigurationApiTests
{
    internal sealed record RoomScenario(AppUser Chief, AppUser Examiner, Guid ScheduleId, Guid PaperId,
        DateTimeOffset StartsAt, DateTimeOffset EndsAt);

    internal async Task<RoomScenario> PublishedRoom()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        var preview = await Data(await bulk.Send("/preview", scenario.Examiner, scenario.Request));
        var created = await Data(await bulk.Send("", scenario.Examiner,
            ExamScheduleBulkApiTests.Creation(scenario.Request, preview.GetProperty("planHash").GetString()!)));
        var id = created.GetProperty("schedules")[0].GetProperty("examScheduleId").GetGuid();
        await Data(await Send(HttpMethod.Patch, $"/examschedules/{id}/publish", scenario.Examiner));
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var chiefId = await db.InvigilatorAssignments.Where(assignment => assignment.ExamScheduleId == id && assignment.AssignmentRole == InvigilatorRole.Chief)
            .Select(assignment => assignment.LecturerId).SingleAsync();
        var paperId = await db.ExamPapers.Where(paper => paper.ExamSubjectId == scenario.Request.ExamSubjectId && paper.Status == ExamPaperStatus.Published)
            .Select(paper => paper.ExamPaperId).FirstAsync();
        Clock.Now = scenario.Request.StartsAt;
        return new(scenario.Lecturers.Single(user => user.UserId == chiefId), scenario.Examiner, id, paperId, scenario.Request.StartsAt, scenario.Request.EndsAt);
    }

    internal Task<HttpResponseMessage> Open(RoomScenario room) => Send(HttpMethod.Post,
        $"/lecturer/exam-schedules/{room.ScheduleId}/open", room.Chief, new { examPaperId = room.PaperId });

    [Fact]
    public async Task Open_Room_In_Another_School_Blocks_Even_NoOp_Until_Chief_Closes_It()
    {
        var room = await PublishedRoom();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var otherSchool = await db.Universities.Where(school => school.UniversityId != room.Examiner.UniversityId).Select(school => school.UniversityId).FirstAsync();
        var admin = await Actor(universityId: otherSchool);
        var before = await Current(admin);
        await Data(await Open(room));
        var status = await Data(await Send(HttpMethod.Get, Base + "/edit-status", admin));
        Assert.False(status.GetProperty("canEdit").GetBoolean());
        Assert.Equal(1, status.GetProperty("openScheduleCount").GetInt32());
        Assert.Equal(0, status.GetProperty("activeAttemptCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, Base + "/current", admin, Request(), before.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, Base + "/current", admin, Request(hold: 501), before.Tag)).StatusCode);
        Clock.Now = room.EndsAt;
        // Passing endsAt alone does not clear the Open state.
        Assert.False((await Data(await Send(HttpMethod.Get, Base + "/edit-status", admin))).GetProperty("canEdit").GetBoolean());
        await Data(await Send(HttpMethod.Post, $"/lecturer/exam-schedules/{room.ScheduleId}/close", room.Chief));
        Assert.True((await Data(await Send(HttpMethod.Get, Base + "/edit-status", admin))).GetProperty("canEdit").GetBoolean());
        await Data(await Send(HttpMethod.Put, Base + "/current", admin, Request(hold: 501), before.Tag));
    }

    [Fact]
    public async Task Persisted_Active_Attempt_Blocks_Even_If_No_Open_Room_Is_Left()
    {
        var room = await PublishedRoom();
        var admin = await Actor();
        var before = await Current(admin);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var enrollmentId = await db.ExamEnrollments.Where(enrollment => enrollment.ExamScheduleId == room.ScheduleId).Select(enrollment => enrollment.EnrollmentId).FirstAsync();
        var attempt = new ExamAttempt { EnrollmentId = enrollmentId, ExamPaperId = room.PaperId, PaperVersion = 1,
            StartedAt = room.StartsAt, DeadlineAt = room.StartsAt.AddMinutes(1), ShiftEndsAt = room.EndsAt, DurationMinutes = 1 };
        db.Add(attempt);
        await db.SaveChangesAsync();
        Clock.Now = room.EndsAt.AddDays(1);
        var status = await Data(await Send(HttpMethod.Get, Base + "/edit-status", admin));
        Assert.Equal(0, status.GetProperty("openScheduleCount").GetInt32());
        Assert.Equal(1, status.GetProperty("activeAttemptCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, Base + "/current", admin, Request(hold: 501), before.Tag)).StatusCode);
        Assert.Equal(before.Tag, (await Current(admin)).Tag);
    }

    private sealed record GestureScope(Guid? UniversityId, Guid? UserId, bool IsSystemAdministrator) : IUniversityContext;

    [Fact]
    public async Task Scoped_DbContext_Cannot_Edit_Delete_Old_Versions_Or_Add_A_Binding_Without_A_New_Version()
    {
        var admin = await Actor();
        var initial = await Current(admin);
        var saved = await Data(await Send(HttpMethod.Put, Base + "/current", admin,
            Request(bindings: [new { gestureCode = "TEST_G1", actionCode = "TEST_A1", isEnabled = false }]), initial.Tag));
        var settingId = saved.GetProperty("settingId").GetGuid();
        var scope = new GestureScope(admin.UniversityId, admin.UserId, true);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, scope))
        {
            (await db.GestureSettings.SingleAsync(setting => setting.SettingId == settingId)).HoldDurationMs = 42;
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, scope))
        {
            db.GestureBindings.Remove(await db.GestureBindings.SingleAsync(binding => binding.SettingId == settingId));
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, scope))
        {
            db.GestureBindings.Add(new GestureBinding { SettingId = settingId, GestureCode = "TEST_G2", ActionCode = "TEST_A1", UpdatedBy = admin.UserId });
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        var staff = await Actor(UserRole.Staff);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new GestureScope(staff.UniversityId, staff.UserId, false)))
        {
            var setting = new GestureSetting { Version = 3, UpdatedBy = staff.UserId };
            db.AddRange(setting, new AuditLog { ActorId = staff.UserId, EntityId = setting.SettingId, EntityType = "GestureConfiguration", Action = "UpdateGestureConfiguration" });
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
    }
}
