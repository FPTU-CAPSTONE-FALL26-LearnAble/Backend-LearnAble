using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamScheduleBulkRepository
{
    Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct);
    Task<AuditLog?> GetCreationAsync(Guid actorId, Guid universityId, Guid requestId, CancellationToken ct);
    Task<BulkExamSchedulingData> GetResourcesAsync(List<Guid> roomIds, List<Guid> studentIds, List<Guid> lecturerIds,
        DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken ct, Guid? excludedShiftId = null);
    void AddCreationAudit(AuditLog audit);
}
