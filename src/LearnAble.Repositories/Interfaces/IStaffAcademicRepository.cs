using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Interfaces;

public enum AcademicResource { University, Curriculum, Student }
public interface IStaffAcademicRepository
{
    Task<IRepositoryTransaction?> BeginWriteAsync(AcademicResource resource, Guid id, CancellationToken ct);
    Task<AppUser?> GetActorAsync(Guid id, CancellationToken ct);
    Task<University?> GetUniversityAsync(Guid id, CancellationToken ct);
    Task<UniversityExamPolicy?> GetPolicyAsync(Guid id, CancellationToken ct);
    Task<Curriculum?> GetCurriculumAsync(Guid id, CancellationToken ct);
    Task<Major?> GetMajorAsync(Guid id, CancellationToken ct);
    Task<StudentProfile?> GetStudentAsync(Guid id, CancellationToken ct);
    Task<List<Subject>> GetSubjectsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<List<Subject>> GetCurriculumSubjectsAsync(Guid id, CancellationToken ct);
    Task<List<CurriculumSubject>> GetCurriculumMappingsAsync(Guid id, CancellationToken ct);
    Task<bool> HasActiveAttemptAsync(Guid studentId, CancellationToken ct);
    Task SavePolicyAsync(UniversityExamPolicy policy, bool isNew, AuditLog audit, CancellationToken ct);
    Task ReplaceSubjectsAsync(Curriculum curriculum, IReadOnlyCollection<Guid> ids, AuditLog audit, CancellationToken ct);
    Task SaveStudentAsync(StudentProfile profile, AuditLog audit, CancellationToken ct);
}
