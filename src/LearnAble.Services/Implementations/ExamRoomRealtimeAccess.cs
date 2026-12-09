using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Implementations;

public sealed class ExamRoomRealtimeAccess(IExamRoomRealtimeAccessRepository repository) : IExamRoomRealtimeAccess
{
    public async Task<bool> CanSubscribeAsync(Guid scheduleId, ExamRoomRealtimeActor actor, CancellationToken token)
    {
        // JWT lifetime follows the authentication clock, independently of the domain's examination clock.
        if (scheduleId == Guid.Empty || actor.UserId == Guid.Empty || actor.UniversityId == Guid.Empty ||
            actor.ExpiresAt <= DateTimeOffset.UtcNow || actor.Role is not ("Lecturer" or "Examiner"))
        {
            return false;
        }
        var data = await repository.GetAsync(scheduleId, actor.UniversityId, actor.UserId, token);
        return data is not null && data.Active && !data.MustChangePassword && data.Role == actor.Role &&
            data.SecurityVersion == actor.SecurityVersion && data.SessionId == actor.SessionId && (actor.Role == "Examiner" || data.Assigned);
    }
}
