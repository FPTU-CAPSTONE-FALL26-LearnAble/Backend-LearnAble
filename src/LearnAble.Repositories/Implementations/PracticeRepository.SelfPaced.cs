using System.Buffers.Binary;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class PracticeRepository
{
    private IQueryable<PracticeSession> Activities => db.Set<PracticeSession>().Where(s => s.Mode == "SelfPaced");
    private IQueryable<PracticeSession> ActivityDetails => Activities.Include(s => s.ExamPaper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject);
    private IQueryable<PracticeAttempt> AttemptDetails => db.Set<PracticeAttempt>()
        .Include(a => a.Participant).ThenInclude(p => p.Student).ThenInclude(u => u.StudentProfile)
        .Include(a => a.Participant).ThenInclude(p => p.Session).ThenInclude(s => s.ExamPaper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject)
        .Include(a => a.Answers).Include(a => a.CodingSubmissions).AsSplitQuery();
    private IQueryable<PracticeSession> Eligible(Guid studentId) => Activities.Where(s => s.Status == "Published" &&
        s.ExamPaper.ExamSubject.Subject.IsActive && s.ExamPaper.Status == Enums.ExamPaperStatus.Published && s.ExamPaper.ExamSubject.Status != Enums.ExamSubjectStatus.Archived &&
        (s.AccessScope == "University" || db.Set<CurriculumSubject>().Any(cs => cs.SubjectId == s.ExamPaper.ExamSubject.SubjectId &&
            db.StudentProfiles.Any(p => p.UserId == studentId && p.CurriculumId == cs.CurriculumId))));
    public async Task<Page<PracticeSession>> ActivitiesAsync(Guid universityId, Guid actor, bool student, string? search, Guid? subjectId, int page, int pageSize, CancellationToken ct)
    {
        var allowed = student ? Eligible(actor) : Activities.Where(s => s.ExamPaper.ExamSubject.CreatedBy == actor);
        var query = ActivityDetails.AsNoTracking().Where(s => s.ExamPaper.ExamSubject.Subject.UniversityId == universityId && allowed.Any(a => a.PracticeSessionId == s.PracticeSessionId));
        if (subjectId.HasValue) { query = query.Where(s => s.ExamPaper.ExamSubject.SubjectId == subjectId); }
        if (!string.IsNullOrWhiteSpace(search))
        { var text = search.Trim().ToLowerInvariant(); query = query.Where(s => s.Name.ToLower().Contains(text) || s.ExamPaper.PaperCode.ToLower().Contains(text) || s.ExamPaper.ExamSubject.Subject.SubjectCode.ToLower().Contains(text)); }
        return new(await query.OrderBy(s => s.Name).ThenBy(s => s.PracticeSessionId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct), await query.CountAsync(ct));
    }
    public Task<PracticeSession?> ActivityAsync(Guid id, CancellationToken ct) => ActivityDetails.SingleOrDefaultAsync(s => s.PracticeSessionId == id, ct);
    public async Task LockActivityAsync(Guid id, bool write, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) { return; }
        if (write) { await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM practice_session WHERE practice_session_id = {id} FOR UPDATE", ct); }
        else { await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM practice_session WHERE practice_session_id = {id} FOR SHARE", ct); }
    }
    public async Task LockStartAsync(Guid id, Guid studentId, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) { return; }
        var key = BinaryPrimitives.ReadInt64LittleEndian(id.ToByteArray()) ^ BinaryPrimitives.ReadInt64LittleEndian(studentId.ToByteArray());
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
    }
    public Task<bool> EligibleAsync(Guid id, Guid studentId, CancellationToken ct) => Eligible(studentId).AnyAsync(s => s.PracticeSessionId == id, ct);
    public Task<PracticeParticipant?> ParticipantAsync(Guid id, Guid studentId, CancellationToken ct) => db.Set<PracticeParticipant>().SingleOrDefaultAsync(p => p.PracticeSessionId == id && p.StudentId == studentId, ct);
    public Task<PracticeAttempt?> StartOperationAsync(Guid participantId, Guid operationId, CancellationToken ct) => db.Set<PracticeAttempt>().AsNoTracking().SingleOrDefaultAsync(a => a.PracticeParticipantId == participantId && a.StartOperationId == operationId, ct);
    public Task<PracticeAttempt?> ActiveAsync(Guid participantId, CancellationToken ct) => db.Set<PracticeAttempt>().AsNoTracking().SingleOrDefaultAsync(a => a.PracticeParticipantId == participantId && a.Status == "Active", ct);
    public async Task<int> NextNumberAsync(Guid participantId, CancellationToken ct) => (await db.Set<PracticeAttempt>().Where(a => a.PracticeParticipantId == participantId).MaxAsync(a => (int?)a.AttemptNumber, ct) ?? 0) + 1;
    public async Task<PracticeAttempt?> AttemptAsync(Guid id, Guid actor, bool student, bool locked, CancellationToken ct)
    {
        var allowed = db.Set<PracticeAttempt>().Where(a => a.PracticeAttemptId == id && a.Participant.Session.Mode == "SelfPaced" &&
            (student ? a.Participant.StudentId == actor : a.Participant.Session.ExamPaper.ExamSubject.CreatedBy == actor));
        if (!await allowed.AnyAsync(ct)) { return null; }
        if (locked && db.Database.IsNpgsql()) { await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM practice_attempt WHERE practice_attempt_id = {id} FOR UPDATE", ct); }
        return await AttemptDetails.SingleOrDefaultAsync(a => a.PracticeAttemptId == id, ct);
    }
    private IQueryable<PracticeAttemptSummary> Summaries(Guid id, Guid actor, bool student, List<Guid> essayIds)
    {
        return from a in db.Set<PracticeAttempt>().AsNoTracking()
               where a.Participant.PracticeSessionId == id && a.Participant.Session.Mode == "SelfPaced" &&
                   (student ? a.Participant.StudentId == actor : a.Participant.Session.ExamPaper.ExamSubject.CreatedBy == actor)
               let latest = a.CodingSubmissions.Where(j => !j.IsRun && !a.CodingSubmissions.Any(n => !n.IsRun && n.QuestionId == j.QuestionId && n.Sequence > j.Sequence))
               let pendingCode = latest.Any(j => j.Status != CodingJobStatus.Completed || j.Score == null)
               let manualMissing = a.Answers.Count(x => essayIds.Contains(x.QuestionId) && x.Score != null) < essayIds.Count
               let complete = a.Status == "Submitted" && !pendingCode && !manualMissing
               let autoScore = a.Answers.Where(x => !essayIds.Contains(x.QuestionId)).Sum(x => x.Score ?? 0) + latest.Sum(j => j.Score ?? 0)
               let manualScore = a.Answers.Where(x => essayIds.Contains(x.QuestionId)).Sum(x => x.Score ?? 0)
               select new PracticeAttemptSummary
               {
                   AttemptId = a.PracticeAttemptId,
                   AttemptNumber = a.AttemptNumber,
                   Status = a.Status,
                   StartedAt = a.StartedAt,
                   DeadlineAt = a.DeadlineAt,
                   SubmittedAt = a.SubmittedAt,
                   Revision = a.Revision,
                   StudentId = a.Participant.StudentId,
                   StudentCode = a.Participant.Student.UserCode,
                   StudentName = a.Participant.Student.FullName,
                   SubmissionReason = a.SubmissionReason,
                   GradingStatus = a.Status != "Submitted" ? "NotGraded" : pendingCode ? "CodingPending" : manualMissing ? "NeedsManual" : "Complete",
                   AutoScore = complete ? autoScore : null,
                   ManualScore = complete ? manualScore : null,
                   TotalScore = complete ? autoScore + manualScore : null,
                   PassScore = a.PassScore
               };
    }
    public async Task<Page<PracticeAttemptSummary>> HistoryAsync(Guid id, Guid actor, bool student, List<Guid> essayIds, int page, int pageSize, CancellationToken ct)
    {
        var query = Summaries(id, actor, student, essayIds);
        return new(await query.OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.AttemptNumber).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct), await query.CountAsync(ct));
    }
    public async Task<PracticeProgressData> ProgressAsync(Guid id, Guid studentId, List<Guid> essayIds, CancellationToken ct)
    {
        var query = Summaries(id, studentId, true, essayIds);
        var latest = await query.OrderByDescending(a => a.AttemptNumber).FirstOrDefaultAsync(ct);
        var best = await query.Where(a => a.TotalScore != null).OrderByDescending(a => a.TotalScore).ThenByDescending(a => a.AttemptNumber).FirstOrDefaultAsync(ct);
        return new(await query.CountAsync(ct), await query.CountAsync(a => a.Status == "Submitted", ct), await query.CountAsync(a => a.Status == "Abandoned", ct),
            latest?.AttemptId, latest?.TotalScore, best?.AttemptId, best?.TotalScore);
    }
    public Task<bool> HasAttemptsAsync(Guid id, CancellationToken ct) => db.Set<PracticeAttempt>().AnyAsync(a => a.Participant.PracticeSessionId == id, ct);
    public Task<Dictionary<Guid, Guid>> ActiveIdsAsync(List<Guid> ids, Guid studentId, DateTimeOffset now, CancellationToken ct) => db.Set<PracticeAttempt>()
        .Where(a => ids.Contains(a.Participant.PracticeSessionId) && a.Participant.StudentId == studentId && a.Status == "Active" && (a.DeadlineAt == null || a.DeadlineAt > now))
        .Select(a => new { ActivityId = a.Participant.PracticeSessionId, AttemptId = a.PracticeAttemptId })
        .ToDictionaryAsync(a => a.ActivityId, a => a.AttemptId, ct);
}
