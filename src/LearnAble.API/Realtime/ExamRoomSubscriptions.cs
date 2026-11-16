using System.Collections.Concurrent;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.API.Realtime;

public sealed record ExamRoomSubscription(Guid ScheduleId, ExamRoomRealtimeActor Actor);

public sealed class ExamRoomSubscriptions
{
    // One active room per connection. Clients must resubscribe after reconnecting.
    private readonly ConcurrentDictionary<string, ExamRoomSubscription> _subscriptions = new();
    public void Subscribe(string connectionId, Guid scheduleId, ExamRoomRealtimeActor actor)
    {
        _subscriptions[connectionId] = new(scheduleId, actor);
    }
    public void Remove(string connectionId) => _subscriptions.TryRemove(connectionId, out _);
    public KeyValuePair<string, ExamRoomSubscription>[] ForSchedule(Guid scheduleId) =>
        _subscriptions.Where(pair => pair.Value.ScheduleId == scheduleId).ToArray();
    public bool IsCurrent(string connectionId, ExamRoomSubscription subscription) =>
        _subscriptions.TryGetValue(connectionId, out var current) && ReferenceEquals(current, subscription);
    public void RemoveIfCurrent(string connectionId, ExamRoomSubscription subscription)
    {
        ((ICollection<KeyValuePair<string, ExamRoomSubscription>>)_subscriptions).Remove(new(connectionId, subscription));
    }
}
