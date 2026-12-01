using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
namespace LearnAble.BE.Repositories.Interfaces;
public interface IUniversityContactRepository
{
    Task<Page<UniversityContactRequest>> ListAsync(string? search, UniversityContactStatus? status, int page, int size, CancellationToken ct);
    Task<UniversityContactRequest?> FindAsync(Guid id, CancellationToken ct);
    void Add(UniversityContactRequest request);
    void Audit(AuditLog log);
    Task SaveAsync(CancellationToken ct);
}
