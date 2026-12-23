using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class FaceSignInRepository(LearnAbleDbContext db) : IFaceSignInRepository
{
    // Deliberate pre-login cross-university lookup. No photos or profile data leave this query.
    public async Task<IReadOnlyList<FaceCandidate>> CandidatesAsync(DateTimeOffset now, int leadMinutes,
        int policyVersion, string model, CancellationToken ct)
    {
        var latestEntry = now.AddMinutes(leadMinutes);
        return await (from vector in db.Set<FaceEmbedding>().IgnoreQueryFilters().AsNoTracking()
                      join user in db.AppUsers.IgnoreQueryFilters() on vector.UserId equals user.UserId
                      join university in db.Universities.IgnoreQueryFilters() on user.UniversityId equals (Guid?)university.UniversityId
                      join preference in db.Set<FaceSignInConsent>().IgnoreQueryFilters() on user.UserId equals preference.UserId into preferences
                      from consent in preferences.DefaultIfEmpty()
                      join photo in db.Set<UserPhoto>().IgnoreQueryFilters() on user.UserId equals photo.UserId
                      where user.Role == UserRole.Student && user.Status == UserStatus.Active && !user.MustChangePassword &&
                          university.Status == UniversityStatus.Active && vector.UniversityId == university.UniversityId &&
                          (consent == null || consent.UniversityId == university.UniversityId && consent.Enabled) &&
                          (consent == null ? Guid.Empty : consent.Revision) == vector.ConsentRevision && photo.Revision == vector.PhotoRevision &&
                          photo.Upload.Status == "Attached" && photo.Upload.UniversityId == university.UniversityId &&
                          vector.ModelVersion == model && vector.Status == "Ready" && vector.EncryptedVector != null &&
                          !db.ExamAttempts.IgnoreQueryFilters().Any(attempt => attempt.Enrollment.StudentId == user.UserId && attempt.Status == ExamAttemptStatus.Active) &&
                          db.ExamEnrollments.IgnoreQueryFilters().Any(e => e.StudentId == user.UserId && e.Status == ExamEnrollmentStatus.Registered &&
                              e.ExamSchedule.ExamSubject.Subject.UniversityId == university.UniversityId &&
                              (e.ExamSchedule.Status == ExamScheduleStatus.Published || e.ExamSchedule.Status == ExamScheduleStatus.Open) &&
                              e.ExamSchedule.EntryOpensAt <= latestEntry && now < e.ExamSchedule.EntryClosesAt &&
                              !db.StudentExamSheets.IgnoreQueryFilters().Any(s => s.EnrollmentId == e.EnrollmentId &&
                                  (s.AttendanceStatus == ExamAttendanceStatus.Absent || s.CheckedOutAt != null)))
                      select new FaceCandidate(user.UserId, university.UniversityId, vector.PhotoRevision, vector.ConsentRevision,
                          user.SecurityVersion, vector.EncryptedVector!)).ToListAsync(ct);
    }

    public Task<FaceSignInConsent?> ConsentAsync(Guid userId, CancellationToken ct) =>
        db.Set<FaceSignInConsent>().AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
    public Task<FaceEmbedding?> EmbeddingAsync(Guid userId, CancellationToken ct) =>
        db.Set<FaceEmbedding>().AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
    public Task<Guid?> PhotoRevisionAsync(Guid userId, CancellationToken ct) =>
        db.Set<UserPhoto>().Where(x => x.UserId == userId).Select(x => (Guid?)x.Revision).SingleOrDefaultAsync(ct);

    public async Task SetConsentAsync(Guid userId, Guid universityId, bool enabled, int policyVersion, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await new RefreshTokenRepository(db).BeginRotationAsync();
        await new RefreshTokenRepository(db).LockUserAsync(userId);
        var row = await db.Set<FaceSignInConsent>().SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (row is null)
        {
            row = new FaceSignInConsent { UserId = userId, UniversityId = universityId, ChangedAt = now, PolicyVersion = policyVersion };
            db.Add(row);
        }
        if (row.Enabled != enabled || row.PolicyVersion != policyVersion)
        {
            row.Enabled = enabled; row.PolicyVersion = policyVersion;
            row.Revision = Guid.NewGuid(); row.ChangedAt = now;
        }
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }

    public async Task AddTicketAsync(FaceSignInTicket ticket, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) { db.Add(ticket); await db.SaveChangesAsync(ct); return; }
        // Anonymous writes are restricted to this fixed insert; no general tenancy bypass.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO face_sign_in_tickets ("TicketHash", "UserId", "UniversityId", "PhotoRevision", "ConsentRevision", "SecurityVersion", "ModelVersion", "ExpiresAt")
            VALUES ({ticket.TicketHash}, {ticket.UserId}, {ticket.UniversityId}, {ticket.PhotoRevision}, {ticket.ConsentRevision}, {ticket.SecurityVersion}, {ticket.ModelVersion}, {ticket.ExpiresAt})
            """, ct);
    }
    public Task<FaceSignInTicket?> TicketAsync(string hash, CancellationToken ct) =>
        db.Set<FaceSignInTicket>().IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.TicketHash == hash, ct);
    public async Task<bool> ConsumeTicketAsync(string hash, DateTimeOffset now, CancellationToken ct)
    {
        var query = db.Set<FaceSignInTicket>().IgnoreQueryFilters().Where(x => x.TicketHash == hash && x.ExpiresAt > now);
        if (db.Database.IsRelational()) return await query.ExecuteDeleteAsync(ct) == 1;
        var row = await query.SingleOrDefaultAsync(ct);
        if (row is null) return false;
        db.Remove(row); await db.SaveChangesAsync(ct); return true;
    }
    // Same scheduling lock as attempt creation, followed by the account row lock in AuthService.
    public Task<IRepositoryTransaction?> BeginConfirmationAsync(CancellationToken ct) =>
        new ExamRoomOperationRepository(db).BeginOperationAsync(ct);

    public async Task<(string Name, string University)?> DisplayAsync(Guid userId, Guid universityId, CancellationToken ct)
    {
        var result = await db.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.UserId == userId && x.UniversityId == universityId)
            .Select(x => new { x.FullName, University = x.University!.Name }).SingleOrDefaultAsync(ct);
        return result is null ? null : (result.FullName, result.University);
    }

    public async Task LogAsync(FaceSignInAttempt attempt, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) { db.Add(attempt); await db.SaveChangesAsync(ct); return; }
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO face_sign_in_attempts ("Id", "UserId", "UniversityId", "CreatedAt", "ClientIp", "Outcome", "Reason", "ModelVersion", "CandidateCount", "BestScore", "SecondScore")
            VALUES ({attempt.Id}, {attempt.UserId}, {attempt.UniversityId}, {attempt.CreatedAt}, {attempt.ClientIp}, {attempt.Outcome}, {attempt.Reason}, {attempt.ModelVersion}, {attempt.CandidateCount}, {attempt.BestScore}, {attempt.SecondScore})
            """, ct);
    }
}
