using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Interfaces;
public interface IPracticeRepository
{
    Task<IRepositoryTransaction?> BeginAsync(CancellationToken token);
    Task<PracticeSession?> GetAsync(Guid id, bool locked, CancellationToken token, Guid? studentId = null);
    Task<ExamPaper?> PaperAsync(Guid id, CancellationToken token);
    Task<AppUser?> UserAsync(Guid id, CancellationToken token);
    Task<List<AppUser>> StudentsAsync(Guid[] ids, CancellationToken token);
    Task<List<PracticeSession>> ListAsync(Guid actor, bool student, CancellationToken token);
    void Add(PracticeSession session);
    void Add(PracticeParticipant participant);
    void Add(PracticeAttempt attempt);
    void Remove(PracticeParticipant participant);
    void Audit(AuditLog entry);
    void AddSubmissionNotification(Notification notification, UserNotification receipt);
    Task SaveAsync(CancellationToken token);
}
public interface IPracticeMaintenanceRepository
{
    Task<List<PracticeDueAttempt>> DueSelfPacedAsync(DateTimeOffset now, CancellationToken token);
    Task<List<PracticeSession>> DueAsync(DateTimeOffset now, CancellationToken token);
    Task SaveAsync(CancellationToken token);
}
public sealed record PracticeDueAttempt(Guid AttemptId, Guid UniversityId, Guid StudentId);
