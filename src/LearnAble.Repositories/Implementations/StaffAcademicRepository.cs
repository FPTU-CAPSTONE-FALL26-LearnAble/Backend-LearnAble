using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

public sealed class StaffAcademicRepository(LearnAbleDbContext db) : GenericRepository<UniversityExamPolicy>(db), IStaffAcademicRepository
{
    public async Task<IRepositoryTransaction?> BeginWriteAsync(AcademicResource resource, Guid id, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) return null;
        var transaction = new RepositoryTransaction(await db.Database.BeginTransactionAsync(ct));
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(db, ct);
            switch (resource)
            {
                case AcademicResource.University:
                    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM university WHERE university_id={id} FOR UPDATE", ct); break;
                case AcademicResource.Curriculum:
                    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM curriculum WHERE curriculum_id={id} FOR UPDATE", ct); break;
                case AcademicResource.Student:
                    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM student_profile WHERE user_id={id} FOR UPDATE", ct); break;
            }
            return transaction;
        }
        catch { await transaction.DisposeAsync(); throw; }
    }
    public Task<AppUser?> GetActorAsync(Guid id, CancellationToken ct) => db.AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.UserId == id, ct);
    public Task<University?> GetUniversityAsync(Guid id, CancellationToken ct) => db.Universities.AsNoTracking().SingleOrDefaultAsync(u => u.UniversityId == id, ct);
    public Task<UniversityExamPolicy?> GetPolicyAsync(Guid id, CancellationToken ct) => db.UniversityExamPolicies.SingleOrDefaultAsync(p => p.UniversityId == id, ct);
    public Task<Curriculum?> GetCurriculumAsync(Guid id, CancellationToken ct) => db.Curriculums.Include(c => c.Major).ThenInclude(m => m.Department).SingleOrDefaultAsync(c => c.CurriculumId == id, ct);
    public Task<Major?> GetMajorAsync(Guid id, CancellationToken ct) => db.Majors.Include(m => m.Department).AsNoTracking().SingleOrDefaultAsync(m => m.MajorId == id, ct);
    public Task<StudentProfile?> GetStudentAsync(Guid id, CancellationToken ct) => db.StudentProfiles.Include(p => p.AppUser).SingleOrDefaultAsync(p => p.UserId == id, ct);
    public Task<List<Subject>> GetSubjectsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => db.Subjects.AsNoTracking().Where(s => ids.Contains(s.SubjectId)).ToListAsync(ct);
    public Task<List<Subject>> GetCurriculumSubjectsAsync(Guid id, CancellationToken ct) => db.CurriculumSubjects.Where(s => s.CurriculumId == id).Select(s => s.Subject).AsNoTracking().OrderBy(s => s.SubjectCode).ToListAsync(ct);
    public Task<List<CurriculumSubject>> GetCurriculumMappingsAsync(Guid id, CancellationToken ct) => db.CurriculumSubjects.AsNoTracking().Include(s => s.Subject)
        .Where(s => s.CurriculumId == id).OrderBy(s => s.Subject.SubjectCode).ToListAsync(ct);
    public Task<bool> HasActiveAttemptAsync(Guid studentId, CancellationToken ct) => db.ExamAttempts.AnyAsync(a => a.Enrollment.StudentId == studentId && a.Status == ExamAttemptStatus.Active, ct);
    public async Task SavePolicyAsync(UniversityExamPolicy policy, bool isNew, AuditLog audit, CancellationToken ct)
    {
        if (isNew) db.UniversityExamPolicies.Add(policy);
        db.AuditLogs.Add(audit);
        await SaveChangesAsync(ct);
    }
    public async Task ReplaceSubjectsAsync(Curriculum curriculum, IReadOnlyCollection<Guid> ids, AuditLog audit, CancellationToken ct)
    {
        var existing = await db.CurriculumSubjects.Where(s => s.CurriculumId == curriculum.CurriculumId).ToListAsync(ct);
        db.CurriculumSubjects.RemoveRange(existing.Where(s => !ids.Contains(s.SubjectId)));
        var oldIds = existing.Select(s => s.SubjectId).ToHashSet();
        db.CurriculumSubjects.AddRange(ids.Where(id => !oldIds.Contains(id)).Select(id => new CurriculumSubject { CurriculumId = curriculum.CurriculumId, SubjectId = id }));
        db.AuditLogs.Add(audit);
        await SaveChangesAsync(ct);
    }
    public async Task SaveStudentAsync(StudentProfile profile, AuditLog audit, CancellationToken ct)
    {
        db.AuditLogs.Add(audit);
        await SaveChangesAsync(ct);
    }
}
