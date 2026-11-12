using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;
public sealed class ExamPaperVersionRepository(LearnAbleDbContext db) : IExamPaperVersionRepository
{
    public Task<ExamPaperVersion?> GetAsync(Guid id, CancellationToken ct) => db.Set<ExamPaperVersion>().Include(v => v.ExamPaper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject).FirstOrDefaultAsync(v => v.PaperVersionId == id, ct);
    public Task<ExamPaperVersion?> ForPaperAsync(Guid paperId, CancellationToken ct) => db.Set<ExamPaperVersion>().Include(v => v.ExamPaper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject).SingleOrDefaultAsync(v => v.ExamPaperId == paperId, ct);
    public Task<List<ExamPaperVersion>> ListAsync(CancellationToken ct) => db.Set<ExamPaperVersion>().Include(v => v.ExamPaper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject).OrderByDescending(v => v.SealedAt).ToListAsync(ct);
    public void Add(ExamPaperVersion version) => db.Add(version);
}
