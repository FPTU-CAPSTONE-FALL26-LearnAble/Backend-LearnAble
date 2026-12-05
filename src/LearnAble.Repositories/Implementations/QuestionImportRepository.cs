using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
using LearnAble.BE.Repositories.Exceptions;
using Npgsql;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class QuestionImportRepository : IQuestionImportRepository
{
    private readonly LearnAbleDbContext _context;
    private readonly IGenericRepository<Question> _questions;

    public QuestionImportRepository(LearnAbleDbContext context, IGenericRepository<Question> questions)
    {
        _context = context;
        _questions = questions;
    }

    public async Task<QuestionImportCatalog?> GetCatalogAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        var subject = await _context.Subjects.AsNoTracking().SingleOrDefaultAsync(s => s.SubjectId == subjectId, cancellationToken);
        if (subject is null)
        {
            return null;
        }

        var topics = await _context.Topics.AsNoTracking().Where(t => t.SubjectId == subjectId)
            .OrderBy(t => t.TopicName).ThenBy(t => t.TopicId)
            .Select(t => new QuestionImportTopic(t.TopicId, t.TopicCode, t.TopicName, t.IsActive)).ToListAsync(cancellationToken);
        var types = await _context.ExamTypes.AsNoTracking().OrderBy(t => t.Code)
            .Select(t => new QuestionImportExamType(t.ExamTypeId, t.Code, t.Name, t.IsActive)).ToListAsync(cancellationToken);
        return new QuestionImportCatalog(subject.SubjectId, subject.SubjectCode, subject.SubjectNameEn, subject.IsActive, topics, types);
    }

    public Task<bool> IsLecturerAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _context.AppUsers.AsNoTracking().AnyAsync(u => u.UserId == userId && u.Role == UserRole.Lecturer && u.Status == UserStatus.Active, cancellationToken);
    }

    public async Task<IReadOnlySet<QuestionImportCandidate>> FindDuplicatesAsync(IReadOnlyList<QuestionImportCandidate> candidates, CancellationToken cancellationToken)
    {
        var desired = candidates.ToHashSet();
        var matches = new HashSet<QuestionImportCandidate>();
        if (desired.Count == 0)
        {
            return matches;
        }

        var topics = candidates.Select(c => c.TopicId).Distinct().ToArray();
        var types = candidates.Select(c => c.ExamTypeId).Distinct().ToArray();
        // Stream only text in the selected scope; retain at most one match per input key.
        var query = _context.Questions.AsNoTracking().Where(q => topics.Contains(q.TopicId) && types.Contains(q.ExamTypeId))
            .Select(q => new { q.TopicId, q.ExamTypeId, q.Content, q.Purpose });
        await foreach (var question in query.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            var key = new QuestionImportCandidate(question.TopicId, question.ExamTypeId, QuestionImportText.Normalize(question.Content), question.Purpose);
            if (desired.Contains(key))
            {
                matches.Add(key);
            }
            if (matches.Count == desired.Count)
            {
                break;
            }
        }
        return matches;
    }

    public async Task<IRepositoryTransaction?> BeginImportAsync(Guid subjectId, Guid actorId, Guid[] topicIds, Guid[] examTypeIds, CancellationToken cancellationToken)
    {
        if (!_context.Database.IsRelational())
        {
            return null;
        }

        var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Same lock order for every import. Scoped authorization is rechecked after locks.
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT user_id FROM app_user WHERE user_id = {actorId} FOR SHARE", cancellationToken);
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT subject_id FROM subject WHERE subject_id = {subjectId} FOR SHARE", cancellationToken);
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT topic_id FROM topic WHERE subject_id = {subjectId} AND topic_id = ANY({topicIds}) ORDER BY topic_id FOR SHARE", cancellationToken);
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT exam_type_id FROM exam_type WHERE university_id = (SELECT university_id FROM subject WHERE subject_id = {subjectId}) AND exam_type_id = ANY({examTypeIds}) ORDER BY exam_type_id FOR SHARE", cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch (PostgresException exception) when (exception.SqlState is "40001" or "40P01" or "55P03")
        {
            await transaction.DisposeAsync();
            throw new RepositoryException(PersistenceFailure.Concurrency, inner: exception);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task SaveBatchAsync(IReadOnlyList<Question> questions, CancellationToken cancellationToken)
    {
        _context.Questions.AddRange(questions);
        await _questions.SaveChangesAsync(cancellationToken);
    }
}
