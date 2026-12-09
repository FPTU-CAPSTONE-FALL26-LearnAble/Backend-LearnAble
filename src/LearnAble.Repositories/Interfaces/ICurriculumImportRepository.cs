using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ICurriculumImportRepository
{
    Task<AppUser?> GetActorAsync(Guid id, CancellationToken ct);
    Task<List<Major>> GetMajorsAsync(Guid universityId, CancellationToken ct);
    Task<List<Subject>> GetSubjectsAsync(Guid universityId, CancellationToken ct);
    Task<List<string>> ExistingCodesAsync(string[] codes, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginAsync(CancellationToken ct);
    Task SaveAsync(IReadOnlyList<Curriculum> curriculums, IReadOnlyList<CurriculumSubject> mappings, AuditLog audit, CancellationToken ct);
}
