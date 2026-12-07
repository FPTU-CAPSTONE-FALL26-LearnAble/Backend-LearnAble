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
    public IQueryable<ExamPaperScenarioAudioGeneration> ScenarioJobs => db.Set<ExamPaperScenarioAudioGeneration>();
    public IQueryable<ExamPaperScenarioAudio> ScenarioAudio => db.Set<ExamPaperScenarioAudio>();

    public async Task RefreshScenarioAsync(ExamPaperScenarioAudioGeneration job, bool lockPaper, CancellationToken ct)
    {
        // The caller's transaction keeps the paper unchanged between final verification and commit.
        if (lockPaper && db.Database.IsRelational())
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_paper WHERE exam_paper_id = {job.ExamPaperId} FOR UPDATE", ct);
        }
        await db.Entry(job).ReloadAsync(ct);
        await db.Entry(job.Paper).ReloadAsync(ct);
        await db.Entry(job.Paper.ExamSubject).ReloadAsync(ct);
    }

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
