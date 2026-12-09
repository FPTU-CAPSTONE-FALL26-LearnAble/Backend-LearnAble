using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class CurriculumImportRepository(LearnAbleDbContext db) : GenericRepository<Curriculum>(db), ICurriculumImportRepository
{
    public Task<AppUser?> GetActorAsync(Guid id, CancellationToken ct) => db.AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.UserId == id, ct);
    public Task<List<Major>> GetMajorsAsync(Guid universityId, CancellationToken ct) => db.Majors.AsNoTracking()
        .Include(m => m.Department).Where(m => m.Department.UniversityId == universityId).ToListAsync(ct);
    public Task<List<Subject>> GetSubjectsAsync(Guid universityId, CancellationToken ct) => db.Subjects.AsNoTracking()
        .Where(s => s.UniversityId == universityId).ToListAsync(ct);
    // Curriculum codes have a global unique index, including codes outside this tenant.
    public Task<List<string>> ExistingCodesAsync(string[] codes, CancellationToken ct) => db.Curriculums.IgnoreQueryFilters().AsNoTracking()
        .Where(c => codes.Contains(c.CurriculumCode.ToUpper())).Select(c => c.CurriculumCode).ToListAsync(ct);
    public async Task<IRepositoryTransaction?> BeginAsync(CancellationToken ct) => db.Database.IsRelational()
        ? new RepositoryTransaction(await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)) : null;
    public async Task SaveAsync(IReadOnlyList<Curriculum> curriculums, IReadOnlyList<CurriculumSubject> mappings, AuditLog audit, CancellationToken ct)
    {
        db.Curriculums.AddRange(curriculums);
        db.CurriculumSubjects.AddRange(mappings);
        db.AuditLogs.Add(audit);
        await SaveChangesAsync(ct);
    }
}
