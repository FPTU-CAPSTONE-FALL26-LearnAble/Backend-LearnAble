using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class PracticeApiTests
{
    [Fact]
    public async Task AutomaticallyGradedPracticeDoesNotNotifyLecturer()
    {
        var scenario = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            db.ExamQuestions.Remove(await db.ExamQuestions.SingleAsync(q => q.ExamQuestionId == scenario.Paper.EssayId));
            await db.SaveChangesAsync();
        }
        var session = await Transition(scenario, await Populate(scenario, await Create(scenario)), "open");
        var sessionId = session.GetProperty("sessionId").GetGuid();
        var attemptId = (await Data(await Send(Student(sessionId) + "/attempt", scenario.Student, HttpMethod.Post)))
            .GetProperty("attemptId").GetGuid();
        await Data(await Send(Student(sessionId) + "/submit", scenario.Student, HttpMethod.Post,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));

        await using var verify = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await verify.Notifications.AnyAsync(x => x.RelatedEntityId == attemptId));
    }

    [Fact]
    public async Task ScheduledEssaySubmissionNotifiesOnlyOwnerOnce()
    {
        var scenario = await Setup();
        var session = await Transition(scenario, await Populate(scenario, await Create(scenario)), "open");
        var sessionId = session.GetProperty("sessionId").GetGuid();
        var attempt = await Data(await Send(Student(sessionId) + "/attempt", scenario.Student, HttpMethod.Post));
        var attemptId = attempt.GetProperty("attemptId").GetGuid();
        var request = new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() };
        await Data(await Send(Student(sessionId) + "/submit", scenario.Student, HttpMethod.Post, request));
        await Data(await Send(Student(sessionId) + "/submit", scenario.Student, HttpMethod.Post, request));

        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var notification = await db.Notifications.SingleAsync(x => x.RelatedEntityId == attemptId);
        Assert.Equal(NotificationType.PracticeSubmissionNeedsGrading, notification.NotificationType);
        Assert.Equal($"/api/v1/lecturer/practice-sessions/{sessionId:D}/attempts/{attemptId:D}/grading", notification.ActionUrl);
        Assert.Equal(scenario.Lecturer.UserId, (await db.UserNotifications.SingleAsync(x => x.NotificationId == notification.NotificationId)).UserId);
        Assert.Contains(scenario.Student.FullName, notification.Content);
        var inbox = await Data(await Send("/me/notifications", scenario.Lecturer));
        Assert.Contains(attemptId.ToString(), inbox.GetRawText());
        var otherInbox = await Data(await Send("/me/notifications", scenario.OtherLecturer));
        Assert.DoesNotContain(attemptId.ToString(), otherInbox.GetRawText());
    }

    [Fact]
    public async Task SelfPacedEssayAttemptsEachNotifyOwner()
    {
        var scenario = await Setup();
        var activity = await SelfActivity(scenario);
        var activityId = activity.GetProperty("activityId").GetGuid();
        var firstId = (await Data(await StartSelf(scenario, activityId))).GetProperty("attemptId").GetGuid();
        await Data(await SubmitSelf(scenario, firstId));
        await Data(await SubmitSelf(scenario, firstId));
        var secondId = (await Data(await StartSelf(scenario, activityId))).GetProperty("attemptId").GetGuid();
        await Data(await SubmitSelf(scenario, secondId));

        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var notifications = await db.Notifications.Where(x => x.RelatedEntityId == firstId || x.RelatedEntityId == secondId).ToListAsync();
        Assert.Equal(2, notifications.Count);
        Assert.All(notifications, notification => Assert.Equal(NotificationType.PracticeSubmissionNeedsGrading, notification.NotificationType));
        Assert.All(notifications, notification => Assert.Equal($"/api/v1/lecturer/practice-attempts/{notification.RelatedEntityId:D}/grading", notification.ActionUrl));
        Assert.Equal(2, await db.UserNotifications.CountAsync(x => notifications.Select(n => n.NotificationId).Contains(x.NotificationId) && x.UserId == scenario.Lecturer.UserId));
    }
}
