using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace LearnAble.BE.Repositories.Implementations;
public sealed partial class PracticeRepository(LearnAbleDbContext db) : IPracticeRepository, IPracticeSelfPacedRepository
{
    private sealed class Transaction(IDbContextTransaction transaction) : IRepositoryTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
    internal static IQueryable<PracticeSession> Include(IQueryable<PracticeSession> query, Guid? studentId = null) => query
        .Include(x => x.ExamPaper).ThenInclude(x => x.ExamSubject).ThenInclude(x => x.Subject)
        .Include(x => x.Participants.Where(p => studentId == null || p.StudentId == studentId)).ThenInclude(x => x.Student).ThenInclude(x => x.StudentProfile)
        .Include(x => x.Participants.Where(p => studentId == null || p.StudentId == studentId)).ThenInclude(x => x.Attempts).ThenInclude(x => x.Answers)
        .Include(x => x.Participants.Where(p => studentId == null || p.StudentId == studentId)).ThenInclude(x => x.Attempts).ThenInclude(x => x.CodingSubmissions);
    public async Task<IRepositoryTransaction?> BeginAsync(CancellationToken token) => db.Database.IsRelational()
        ? new Transaction(await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, token)) : null;
    public async Task<PracticeSession?> GetAsync(Guid id, bool locked, CancellationToken token, Guid? studentId = null)
    {
        if (locked && db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM practice_session WHERE practice_session_id = {id} FOR UPDATE", token);
        return await Include(db.Set<PracticeSession>().Where(x => x.Mode == "Scheduled"), studentId).AsSplitQuery().SingleOrDefaultAsync(x => x.PracticeSessionId == id, token);
    }
    public Task<ExamPaper?> PaperAsync(Guid id, CancellationToken token) => db.ExamPapers
        .Include(x => x.ExamSubject).ThenInclude(x => x.Subject).Include(x => x.Questions).SingleOrDefaultAsync(x => x.ExamPaperId == id, token);
    public Task<AppUser?> UserAsync(Guid id, CancellationToken token) => db.AppUsers.Include(x => x.StudentProfile).SingleOrDefaultAsync(x => x.UserId == id, token);
    public Task<List<AppUser>> StudentsAsync(Guid[] ids, CancellationToken token) => db.AppUsers.Include(x => x.StudentProfile).Where(x => ids.Contains(x.UserId)).ToListAsync(token);
    public Task<List<PracticeSession>> ListAsync(Guid actor, bool student, CancellationToken token) => db.Set<PracticeSession>().Include(x => x.ExamPaper).ThenInclude(x => x.ExamSubject).Include(x => x.Participants)
        .Where(x => x.Mode == "Scheduled" && (student ? x.Participants.Any(p => p.StudentId == actor) && x.Status != "Draft" : x.ExamPaper.ExamSubject.CreatedBy == actor))
        .OrderByDescending(x => x.OpensAt).Take(200).AsSplitQuery().ToListAsync(token);
    public void Add(PracticeSession session) => db.Add(session);
    public void Add(PracticeParticipant participant) => db.Add(participant);
    public void Add(PracticeAttempt attempt) => db.Add(attempt);
    public void Remove(PracticeParticipant participant) => db.Remove(participant);
    public void Audit(AuditLog entry) => db.AuditLogs.Add(entry);
    public void AddSubmissionNotification(Notification notification, UserNotification receipt)
    {
        db.Notifications.Add(notification);
        db.UserNotifications.Add(receipt);
    }
    public async Task SaveAsync(CancellationToken token)
    {
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException) { throw new LearnAble.BE.Repositories.Exceptions.ExamPersistenceException(true, "Practice changed. Reload and retry."); }
        catch (DbUpdateException) { throw new LearnAble.BE.Repositories.Exceptions.ExamPersistenceException(false, "Practice data could not be saved."); }
    }
}
// Background maintenance uses an explicitly unscoped context, like the existing signal maintenance repository.
public sealed class PracticeMaintenanceRepository(DbContextOptions<LearnAbleDbContext> options) : IPracticeMaintenanceRepository, IAsyncDisposable
{
    private readonly LearnAbleDbContext _db = new(options);
    public Task<List<PracticeDueAttempt>> DueSelfPacedAsync(DateTimeOffset now, CancellationToken token) => _db.Set<PracticeAttempt>()
        .Where(a => a.Participant.Session.Mode == "SelfPaced" && a.Status == "Active" && a.DeadlineAt != null && a.DeadlineAt <= now)
        .OrderBy(a => a.DeadlineAt).Take(100).Select(a => new PracticeDueAttempt(a.PracticeAttemptId, a.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId, a.Participant.StudentId)).ToListAsync(token);
    public Task<List<PracticeSession>> DueAsync(DateTimeOffset now, CancellationToken token) => PracticeRepository.Include(_db.Set<PracticeSession>())
        .Where(x => x.Mode == "Scheduled" && x.Participants.Any(p => p.Attempts.Any(a => a.SubmittedAt == null && a.DeadlineAt <= now)))
        .OrderBy(x => x.ClosesAt).Take(10).AsSplitQuery().ToListAsync(token);
    public async Task SaveAsync(CancellationToken token) => await _db.SaveChangesAsync(token);
    public ValueTask DisposeAsync() => _db.DisposeAsync();
}
