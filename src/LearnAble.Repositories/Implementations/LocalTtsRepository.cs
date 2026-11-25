using System.Buffers.Binary;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class LocalTtsRepository(LearnAbleDbContext db) : ILocalTtsRepository
{
    public IQueryable<MaterialSlide> Slides => db.Set<MaterialSlide>();
    public IQueryable<SlideAudio> Audio => db.Set<SlideAudio>();
    public IQueryable<TtsGenerationJob> Jobs => db.Set<TtsGenerationJob>();
    public IQueryable<TtsAgentRegistration> Agents => db.Set<TtsAgentRegistration>();
    public IQueryable<Question> Questions => db.Set<Question>();
    public IQueryable<QuestionAudioGeneration> QuestionJobs => db.Set<QuestionAudioGeneration>();
    public IQueryable<QuestionAudio> QuestionAudio => db.Set<QuestionAudio>();
    public IQueryable<QuestionOptionAudio> OptionAudio => db.Set<QuestionOptionAudio>();

    // Authentication happens before university claims exist. No other operation bypasses tenant filters.
    public Task<TtsAgentRegistration?> AuthenticateAsync(string tokenHash, DateTimeOffset now, CancellationToken ct) =>
        db.Set<TtsAgentRegistration>().IgnoreQueryFilters().AsNoTracking().Where(a => a.TokenHash == tokenHash &&
            a.RevokedAt == null && a.ExpiresAt > now && db.AppUsers.IgnoreQueryFilters().Any(u =>
                u.UserId == a.LecturerId && u.UniversityId == a.UniversityId && u.Role == UserRole.Lecturer &&
                u.SecurityVersion == a.SecurityVersion && u.Status == UserStatus.Active && !u.MustChangePassword)).SingleOrDefaultAsync(ct);

    public void Add<T>(T entity) where T : class => db.Add(entity);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);

    public async Task<T> LockedAsync<T>(Guid lecturerId, Func<Task<T>> action, CancellationToken ct)
    {
        if (!db.Database.IsRelational())
        {
            return await action(); // Unit tests only; not evidence of PostgreSQL locking.
        }
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = BinaryPrimitives.ReadInt64LittleEndian(lecturerId.ToByteArray());
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        var result = await action();
        await transaction.CommitAsync(ct);
        return result;
    }
}
