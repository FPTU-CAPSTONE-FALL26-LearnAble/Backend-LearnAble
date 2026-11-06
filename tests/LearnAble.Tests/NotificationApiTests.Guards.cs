using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class NotificationApiTests
{
    private sealed record NotificationScope(Guid? UniversityId, Guid? UserId, bool IsSystemAdministrator = false) : IUniversityContext;

    [Fact]
    public async Task No_Active_Recipients_Cannot_Publish_And_Expired_Drafts_Are_Rejected()
    {
        var s = await Setup();
        var (id, tag) = await Draft(s, Body([s.Exam.Students[0].UserId]));
        var expiring = await Draft(s, Body([s.Exam.Students[1].UserId], expires: _clock.Now.AddMinutes(1)));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.AppUsers.SingleAsync(user => user.UserId == s.Exam.Students[0].UserId)).Status = UserStatus.Inactive;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag)).StatusCode);
        _clock.Now = _clock.Now.AddMinutes(2);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/notifications/{expiring.Id}/publish", s.Staff, tag: expiring.Tag)).StatusCode);
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await check.UserNotifications.AnyAsync(receipt => receipt.NotificationId == id));
        Assert.Equal(NotificationStatus.Draft, (await check.Notifications.SingleAsync(notification => notification.NotificationId == id)).Status);
    }

    [Fact]
    public async Task Save_Guards_Reject_Global_Staff_Announcements_And_Other_Users_Read_State()
    {
        var s = await Setup();
        var (id, tag) = await Draft(s);
        await Data(await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new NotificationScope(s.Staff.UniversityId, s.Staff.UserId)))
        {
            db.Notifications.Add(new Notification { CreatedBy = s.Staff.UserId, UniversityId = null, Title = "Invalid", Content = "Invalid",
                CreatedAt = _clock.Now, UpdatedAt = _clock.Now, AudienceConfig = "{}" });
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new NotificationScope(s.Exam.Students[1].UniversityId, s.Exam.Students[1].UserId)))
        {
            var receipt = await db.UserNotifications.SingleAsync(receipt => receipt.NotificationId == id && receipt.UserId == s.Exam.Students[0].UserId);
            receipt.ReadAt = _clock.Now;
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new NotificationScope(s.Staff.UniversityId, s.Staff.UserId)))
        {
            (await db.Notifications.SingleAsync(notification => notification.NotificationId == id)).Content = "Overwrite after publication";
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions, new NotificationScope(s.Staff.UniversityId, s.Staff.UserId)))
        {
            db.UserNotifications.Add(new UserNotification { NotificationId = id, UserId = s.Exam.Students[1].UserId, ReceivedAt = _clock.Now });
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
    }
}
