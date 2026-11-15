using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamShiftAllocationRepository
{
    Task<AuditLog?> GetReceiptAsync(Guid requestId, Guid actorId, Guid universityId, CancellationToken cancellationToken);
    Task<Page<ExamInvigilatorAccount>> GetCandidatesAsync(DateTimeOffset startsAt, DateTimeOffset endsAt,
        IReadOnlyList<Guid> slotIds, int page, int pageSize, string? search, CancellationToken cancellationToken);
    Task<List<ExamInvigilatorAccount>> FindAccountsAsync(IReadOnlyList<string> codes, DateTimeOffset startsAt,
        DateTimeOffset endsAt, IReadOnlyList<Guid> slotIds, CancellationToken cancellationToken);
}
