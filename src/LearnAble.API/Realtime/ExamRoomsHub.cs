using System.Globalization;
using System.Security.Claims;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
namespace LearnAble.BE.API.Realtime;

[Authorize(Roles = "Lecturer,Examiner")]
public sealed class ExamRoomsHub(IExamRoomRealtimeAccess access, ExamRoomSubscriptions subscriptions) : Hub
{
    public const string Path = "/hubs/exam-rooms";

    public async Task SubscribeSchedule(Guid scheduleId)
    {
        var actor = Actor();
        if (!await access.CanSubscribeAsync(scheduleId, actor, Context.ConnectionAborted))
        {
            // A failed switch must not leave a previous room subscribed by accident.
            subscriptions.Remove(Context.ConnectionId);
            throw new HubException("Exam room subscription is not permitted.");
        }
        subscriptions.Subscribe(Context.ConnectionId, scheduleId, actor);
    }

    public Task UnsubscribeSchedule(Guid scheduleId)
    {
        foreach (var pair in subscriptions.ForSchedule(scheduleId))
        {
            if (pair.Key == Context.ConnectionId)
            {
                subscriptions.RemoveIfCurrent(pair.Key, pair.Value);
            }
        }
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        subscriptions.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    private ExamRoomRealtimeActor Actor()
    {
        var user = Context.User;
        if (user?.Identity?.IsAuthenticated != true || !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !Guid.TryParse(user.FindFirstValue("university_id"), out var universityId) ||
            !long.TryParse(user.FindFirstValue("exp"), NumberStyles.None, CultureInfo.InvariantCulture, out var expiry) ||
            expiry <= 0 || expiry > 253402300799)
        {
            throw new HubException("A valid authenticated session is required.");
        }
        var rawVersion = user.FindFirstValue("security_version");
        long version = 0;
        if (rawVersion is not null && (!long.TryParse(rawVersion, NumberStyles.None, CultureInfo.InvariantCulture, out version) || version < 0))
        {
            throw new HubException("A valid authenticated session is required.");
        }
        var rawSession = user.FindFirstValue("session_id");
        Guid? sessionId = null;
        if (rawSession is not null)
        {
            if (!Guid.TryParse(rawSession, out var parsedSession) || parsedSession == Guid.Empty)
                throw new HubException("A valid authenticated session is required.");
            sessionId = parsedSession;
        }
        return new(userId, universityId, user.FindFirstValue(ClaimTypes.Role) ?? "", version, DateTimeOffset.FromUnixTimeSeconds(expiry), sessionId);
    }
}
