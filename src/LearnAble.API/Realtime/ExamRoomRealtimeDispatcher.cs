using System.Threading.Channels;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
namespace LearnAble.BE.API.Realtime;

public sealed record ExamRoomChangedMessage(Guid EventId, Guid ScheduleId, string ChangeType, DateTimeOffset OccurredAt);

public sealed class ExamRoomRealtimeDispatcher(IHubContext<ExamRoomsHub> hub, ExamRoomSubscriptions subscriptions,
    IServiceScopeFactory scopes, ILogger<ExamRoomRealtimeDispatcher> logger) : BackgroundService, IExamRoomChangePublisher
{
    private readonly Channel<(Guid ScheduleId, ExamRoomChangeKind Kind)> _queue = Channel.CreateBounded<(Guid, ExamRoomChangeKind)>(
        new BoundedChannelOptions(1024) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest });

    public void Publish(Guid scheduleId, ExamRoomChangeKind changeKind)
    {
        // Delivery is best effort: a full queue never turns a committed attendance command into a failure.
        _queue.Writer.TryWrite((scheduleId, changeKind));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await _queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
                var batch = new HashSet<(Guid ScheduleId, ExamRoomChangeKind Kind)>();
                for (var count = 0; count < 256 && _queue.Reader.TryRead(out var item); count++)
                {
                    batch.Add(item);
                }
                foreach (var item in batch)
                {
                    await DispatchAsync(item.ScheduleId, item.Kind, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public async Task DispatchAsync(Guid scheduleId, ExamRoomChangeKind kind, CancellationToken token)
    {
        var message = new ExamRoomChangedMessage(Guid.NewGuid(), scheduleId, kind.ToString(), DateTimeOffset.UtcNow);
        foreach (var pair in subscriptions.ForSchedule(scheduleId))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var access = scope.ServiceProvider.GetRequiredService<IExamRoomRealtimeAccess>();
                if (!await access.CanSubscribeAsync(scheduleId, pair.Value.Actor, token))
                {
                    subscriptions.RemoveIfCurrent(pair.Key, pair.Value);
                    continue;
                }
                if (subscriptions.IsCurrent(pair.Key, pair.Value))
                {
                    await hub.Clients.Client(pair.Key).SendAsync("ExamRoomChanged", message, token);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // No payloads, tokens or query strings in transport diagnostics. Polling reconciles missed invalidations.
                logger.LogWarning("Exam room notification failed ({ErrorType}).", exception.GetType().Name);
            }
        }
    }
}
