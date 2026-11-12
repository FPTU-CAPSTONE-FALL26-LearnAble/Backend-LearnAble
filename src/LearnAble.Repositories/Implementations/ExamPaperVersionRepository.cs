using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamPaperVersionRepository : IExamPaperVersionRepository
{
    private readonly LearnAbleDbContext _context;

    public ExamPaperVersionRepository(LearnAbleDbContext context)
    {
        _context = context;
    }

    public Task<ExamPaperVersion?> GetByIdAsync(Guid versionId, CancellationToken cancellationToken)
    {
        return _context.Set<ExamPaperVersion>()
            .Include(version => version.ExamPaper)
            .ThenInclude(paper => paper.ExamSubject)
            .ThenInclude(exam => exam.Subject)
            .FirstOrDefaultAsync(version => version.PaperVersionId == versionId, cancellationToken);
    }

    public Task<ExamPaperVersion?> GetByPaperIdAsync(Guid paperId, CancellationToken cancellationToken)
    {
        return _context.Set<ExamPaperVersion>()
            .Include(version => version.ExamPaper)
            .ThenInclude(paper => paper.ExamSubject)
            .ThenInclude(exam => exam.Subject)
            .SingleOrDefaultAsync(version => version.ExamPaperId == paperId, cancellationToken);
    }

    public Task<List<ExamPaperVersion>> GetVersionsAsync(CancellationToken cancellationToken)
    {
        return _context.Set<ExamPaperVersion>()
            .Include(version => version.ExamPaper)
            .ThenInclude(paper => paper.ExamSubject)
            .ThenInclude(exam => exam.Subject)
            .OrderByDescending(version => version.SealedAt)
            .ToListAsync(cancellationToken);
    }

    public void AddVersion(ExamPaperVersion version)
    {
        _context.Add(version);
    }
}
