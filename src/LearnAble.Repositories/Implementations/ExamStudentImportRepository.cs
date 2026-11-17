using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamStudentImportRepository : IExamStudentImportRepository
{
    private readonly LearnAbleDbContext _context;

    public ExamStudentImportRepository(LearnAbleDbContext context)
    {
        _context = context;
    }

    public Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken cancellationToken)
    {
        return _context.AppUsers.AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId, cancellationToken);
    }

    public Task<ExamStudentImportContext?> GetExamAsync(Guid examSubjectId, CancellationToken cancellationToken)
    {
        return _context.ExamSubjects.AsNoTracking()
            .Where(exam => exam.ExamSubjectId == examSubjectId)
            .Select(exam => new ExamStudentImportContext(exam.ExamSubjectId, exam.Subject.UniversityId, exam.Name, exam.Status, exam.CreatedBy, exam.Purpose))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ExamStudentImportAccount>> FindAccountsAsync(IReadOnlyList<string> normalizedCodes, CancellationToken cancellationToken)
    {
        var matches = new List<ExamStudentImportAccount>();
        // Bounded set-based queries: 10 queries for 10,000 codes, never one query per spreadsheet row.
        foreach (var batch in normalizedCodes.Chunk(1000))
        {
            var query = from user in _context.AppUsers.AsNoTracking()
                        where batch.Contains(user.UserCode.ToUpper())
                        join profile in _context.StudentProfiles.AsNoTracking() on user.UserId equals profile.UserId into profiles
                        from profile in profiles.DefaultIfEmpty()
                        select new ExamStudentImportAccount(user.UserId, user.UserCode, user.FullName, user.Role, user.Status,
                            profile != null, profile == null ? null : profile.EnrollmentStatus);
            matches.AddRange(await query.ToListAsync(cancellationToken));
        }
        return matches;
    }
}
