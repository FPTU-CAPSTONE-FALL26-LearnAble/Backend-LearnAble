using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamTimeExtensionRepository : GenericRepository<ExamAttempt>, IExamTimeExtensionRepository
{
    public ExamTimeExtensionRepository(LearnAbleDbContext context) : base(context) { }

    public Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct) =>
        Context.AppUsers.AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId, ct);

    public Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, bool tracked, CancellationToken ct)
    {
        var query = Context.ExamAttempts.Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamShift)
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .AsQueryable();
        return (tracked ? query : query.AsNoTracking()).SingleOrDefaultAsync(attempt => attempt.AttemptId == attemptId, ct);
    }

    public async Task<AuditLog?> GetOperationAsync(Guid operationId, Guid universityId, CancellationToken ct)
    {
        var query = Context.AuditLogs.AsNoTracking();
        if (!Context.Database.IsRelational())
        {
            // InMemory cannot translate PostgreSQL JsonContains; lookup only the
            // exact operation key and explicitly verify its school before return.
            query = query.IgnoreQueryFilters();
        }
        var audit = await query.SingleOrDefaultAsync(audit => audit.Id == operationId, ct);
        if (audit is null) return null;
        using var json = JsonDocument.Parse(audit.Changes);
        return json.RootElement.TryGetProperty("universityId", out var school) && school.GetGuid() == universityId ? audit : null;
    }

    public void AddAudit(AuditLog audit) => Context.AuditLogs.Add(audit);
    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);
}
