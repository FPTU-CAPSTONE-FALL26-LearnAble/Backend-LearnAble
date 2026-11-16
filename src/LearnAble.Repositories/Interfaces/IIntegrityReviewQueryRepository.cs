using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IIntegrityReviewQueryRepository
{
    Task<Page<IntegrityReviewRow>> ListAsync(Guid universityId, IntegrityReviewFilter filter, CancellationToken token);
    Task<List<ExamAttemptSignalIncident>> IncidentsAsync(Guid attemptId, CancellationToken token);
}
