using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamPaperScenarioRepository(LearnAbleDbContext db) : GenericRepository<ExamPaperScenarioAudio>(db), IExamPaperScenarioRepository
{
    public Task<ExamPaper?> PaperAsync(Guid id, CancellationToken ct) => db.ExamPapers
        .Include(x => x.ExamSubject).ThenInclude(x => x.Subject).SingleOrDefaultAsync(x => x.ExamPaperId == id, ct);
    public Task<ExamPaperScenarioAudio?> AudioAsync(Guid id, CancellationToken ct) =>
        db.Set<ExamPaperScenarioAudio>().SingleOrDefaultAsync(x => x.ExamPaperId == id, ct);
    public Task<ExamPaperScenarioAudioGeneration?> JobAsync(Guid id, CancellationToken ct) =>
        db.Set<ExamPaperScenarioAudioGeneration>().SingleOrDefaultAsync(x => x.ExamPaperId == id, ct);
    public void Add(ExamPaperScenarioAudio audio) => db.Add(audio);
    public void Add(ExamPaperScenarioAudioGeneration job) => db.Add(job);
    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);
}
