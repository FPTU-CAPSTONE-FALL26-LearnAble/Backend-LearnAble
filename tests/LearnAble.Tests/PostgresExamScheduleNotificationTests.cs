using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamScheduleNotificationTests
{
    [PostgresExamFact]
    public async Task Schedule_Publication_And_Notifications_Roll_Back_Together_And_Concurrent_Retry_Does_Not_Resend()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var options = PostgresNotificationTests.Options(failure);
        using var factory = new AudioApiFactory(options);
        var (s, id) = await ExamScheduleNotificationTests.Prepare(factory);
        using var api = new NotificationApiTests(factory);
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(ExamScheduleStatus.Draft, (await db.ExamSchedules.SingleAsync(schedule => schedule.ExamScheduleId == id)).Status);
            Assert.False(await db.Notifications.AnyAsync(notification => notification.RelatedEntityId == id));
            Assert.False(await db.UserNotifications.AnyAsync(receipt => receipt.Notification.RelatedEntityId == id));
        }
        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner),
            api.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner));
        foreach (var response in responses) await NotificationApiTests.Data(response);
        await using (var db = new LearnAbleDbContext(options))
        {
            var notification = await db.Notifications.SingleAsync(notification => notification.RelatedEntityId == id);
            Assert.Equal(1, await db.Notifications.CountAsync(notification => notification.RelatedEntityId == id));
            var students = await db.ExamEnrollments.CountAsync(enrollment => enrollment.ExamScheduleId == id && enrollment.Status == ExamEnrollmentStatus.Registered);
            var lecturers = await db.InvigilatorAssignments.CountAsync(assignment => assignment.ExamScheduleId == id && assignment.Status == InvigilatorAssignmentStatus.Assigned);
            Assert.Equal(students + lecturers, await db.UserNotifications.CountAsync(receipt => receipt.NotificationId == notification.NotificationId));
        }
    }
}
