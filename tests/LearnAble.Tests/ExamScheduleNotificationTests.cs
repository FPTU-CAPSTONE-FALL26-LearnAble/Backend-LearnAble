using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamScheduleNotificationTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    public ExamScheduleNotificationTests(AudioApiFactory factory) => _factory = factory;

    internal static async Task<(ExamScheduleBulkApiTests.Scenario Scenario, Guid ScheduleId)> Prepare(AudioApiFactory factory)
    {
        using var bulk = new ExamScheduleBulkApiTests(factory);
        var scenario = await bulk.Setup();
        var hash = await bulk.Preview(scenario);
        var result = await ExamScheduleBulkApiTests.Data(await bulk.Send("", scenario.Examiner, ExamScheduleBulkApiTests.Creation(scenario.Request, hash)));
        return (scenario, result.GetProperty("schedules")[0].GetProperty("examScheduleId").GetGuid());
    }

    [Fact]
    public async Task Publishing_Sends_Exactly_Registered_Students_And_Assigned_Lecturers_Once()
    {
        var (s, id) = await Prepare(_factory);
        List<Guid> expected;
        AppUser excludedStudent;
        AppUser excludedLecturer;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            expected = await db.ExamEnrollments.Where(enrollment => enrollment.ExamScheduleId == id).Select(enrollment => enrollment.StudentId).ToListAsync();
            expected.AddRange(await db.InvigilatorAssignments.Where(assignment => assignment.ExamScheduleId == id).Select(assignment => assignment.LecturerId).ToListAsync());
            excludedStudent = s.Students.First(student => !expected.Contains(student.UserId));
            excludedLecturer = s.Lecturers.First(lecturer => !expected.Contains(lecturer.UserId));
            db.AddRange(new ExamEnrollment { ExamScheduleId = id, StudentId = excludedStudent.UserId, Status = ExamEnrollmentStatus.Cancelled },
                new InvigilatorAssignment { ExamScheduleId = id, LecturerId = excludedLecturer.UserId, Status = InvigilatorAssignmentStatus.Cancelled });
            await db.SaveChangesAsync();
        }
        using var api = new NotificationApiTests(_factory);
        Assert.Equal(HttpStatusCode.OK, (await api.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner)).StatusCode);
        Guid notificationId;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var notification = await db.Notifications.SingleAsync(notification => notification.RelatedEntityId == id);
            notificationId = notification.NotificationId;
            Assert.Equal(NotificationStatus.Published, notification.Status);
            Assert.Equal(NotificationType.ExamSchedulePublished, notification.NotificationType);
            Assert.Equal(s.Examiner.UserId, notification.CreatedBy);
            Assert.Contains("UTC+07:00", notification.Content);
            var actual = await db.UserNotifications.Where(receipt => receipt.NotificationId == notificationId).Select(receipt => receipt.UserId).ToListAsync();
            Assert.Equal(expected.Order(), actual.Order());
        }
        foreach (var user in s.Students.Concat(s.Lecturers).Where(user => expected.Contains(user.UserId)))
        {
            var detail = await NotificationApiTests.Data(await api.Send(HttpMethod.Get, $"/me/notifications/{notificationId}", user));
            Assert.Equal(id, detail.GetProperty("relatedEntityId").GetGuid());
            Assert.Equal("ExamSchedule", detail.GetProperty("relatedEntityType").GetString());
            Assert.Equal("ExamSchedulePublished", detail.GetProperty("notificationType").GetString());
        }
        foreach (var user in new[] { excludedStudent, excludedLecturer })
            Assert.Equal(HttpStatusCode.NotFound, (await api.Send(HttpMethod.Get, $"/me/notifications/{notificationId}", user)).StatusCode);
        var recipients = await NotificationApiTests.Data(await api.Send(HttpMethod.Get, $"/notifications/{notificationId}/recipients", s.Examiner));
        Assert.Equal(expected.Count, recipients.GetProperty("totalCount").GetInt32());
        var managed = await api.Send(HttpMethod.Get, $"/notifications/{notificationId}", s.Examiner);
        await NotificationApiTests.Data(managed);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Send(HttpMethod.Post, $"/notifications/{notificationId}/publish", s.Examiner, tag: NotificationApiTests.Tag(managed))).StatusCode);
    }

    [Fact]
    public async Task Invalid_Schedule_Creates_No_Message_And_Old_Published_Schedules_Are_Not_Backfilled()
    {
        var (s, id) = await Prepare(_factory);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            foreach (var assignment in await db.InvigilatorAssignments.Where(assignment => assignment.ExamScheduleId == id).ToListAsync())
                assignment.Status = InvigilatorAssignmentStatus.Cancelled;
            await db.SaveChangesAsync();
        }
        using var api = new NotificationApiTests(_factory);
        Assert.Equal(HttpStatusCode.Conflict, (await api.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner)).StatusCode);
        using var grading = new ExamGradingApiTests(_factory);
        var old = await grading.Setup();
        Assert.Equal(HttpStatusCode.OK, (await api.Send(HttpMethod.Patch, $"/examschedules/{old.ScheduleId}/publish", old.Examiner)).StatusCode);
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await check.Notifications.AnyAsync(notification => notification.RelatedEntityId == id || notification.RelatedEntityId == old.ScheduleId));
        Assert.Equal(ExamScheduleStatus.Draft, (await check.ExamSchedules.SingleAsync(schedule => schedule.ExamScheduleId == id)).Status);
        Assert.Equal(ExamScheduleStatus.Open, (await check.ExamSchedules.SingleAsync(schedule => schedule.ExamScheduleId == old.ScheduleId)).Status);
    }
}
