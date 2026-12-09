namespace LearnAble.BE.Services.Interfaces;

public sealed record ExamRoomRealtimeActor(Guid UserId, Guid UniversityId, string Role, long SecurityVersion, DateTimeOffset ExpiresAt, Guid? SessionId = null);

public interface IExamRoomRealtimeAccess
{
    Task<bool> CanSubscribeAsync(Guid scheduleId, ExamRoomRealtimeActor actor, CancellationToken token);
}
