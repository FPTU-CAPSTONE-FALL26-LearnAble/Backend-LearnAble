using LearnAble.BE.Repositories.Queries;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamRoomRealtimeAccessRepository
{
    Task<ExamRoomRealtimeAccessData?> GetAsync(Guid scheduleId, Guid universityId, Guid userId, CancellationToken token);
}
