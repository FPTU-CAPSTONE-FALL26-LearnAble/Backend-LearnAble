using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

public sealed class ScenarioAudioWorkerRepository(DbContextOptions<LearnAbleDbContext> options) : IAsyncDisposable
{
    private readonly LearnAbleDbContext _db = new(options);
    public async Task<ExamPaperScenarioAudioGeneration?> ClaimAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct)
    {
        var job = await _db.Set<ExamPaperScenarioAudioGeneration>().Include(x => x.Paper)
            .Where(x => x.Status == "Pending" && x.NextAttemptAt <= now || x.Status == "Processing" && x.LockedUntil < now)
            .OrderBy(x => x.NextAttemptAt).FirstOrDefaultAsync(ct);
        if (job is null) { return null; }
        job.Status = "Processing"; job.Revision = Guid.NewGuid(); job.LockedUntil = now + lease;
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return null; }
        return job;
    }
    public async Task<bool> CompleteAsync(Guid id, Guid lease, ExamPaperScenarioAudio? audio, string? error, DateTimeOffset now, CancellationToken ct,
        int maxAttempts = 5, int retryDelaySeconds = 30, int maxRetryDelaySeconds = 1800)
    {
        _db.ChangeTracker.Clear();
        var job = await _db.Set<ExamPaperScenarioAudioGeneration>().SingleOrDefaultAsync(x => x.ExamPaperId == id, ct);
        if (job is null || job.Revision != lease || job.Status != "Processing") { return false; }
        if (audio is not null)
        {
            var current = await _db.Set<ExamPaperScenarioAudio>().SingleOrDefaultAsync(x => x.ExamPaperId == id, ct);
            if (current is null) { _db.Add(audio); }
            else { _db.Entry(current).CurrentValues.SetValues(audio); }
            job.Status = "Ready"; job.ErrorCode = null;
        }
        else
        {
            job.Attempts++; job.Status = job.Attempts >= maxAttempts ? "Failed" : "Pending";
            job.NextAttemptAt = now.AddSeconds(Math.Min(maxRetryDelaySeconds, retryDelaySeconds * Math.Pow(2, Math.Min(job.Attempts - 1, 20))));
            job.ErrorCode = error;
        }
        job.Revision = Guid.NewGuid(); job.LockedUntil = null;
        try { await _db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateConcurrencyException) { return false; }
    }
    public ValueTask DisposeAsync() => _db.DisposeAsync();
}
