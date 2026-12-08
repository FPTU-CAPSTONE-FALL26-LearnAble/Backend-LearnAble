using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using System.Data;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LearnAble.BE.Repositories.Implementations;
public sealed class ExamAuthoringRepository : GenericRepository<ExamSubject>, IExamAuthoringRepository
{
    private const int TemporaryOrderOffset = 1_000_000;
    private readonly LearnAbleDbContext _db;
    private readonly LearnAble.BE.Repositories.Tenancy.IUniversityContext? _access;
    public ExamAuthoringRepository(LearnAbleDbContext db, LearnAble.BE.Repositories.Tenancy.IUniversityContext? access = null) : base(db)
    {
        _db = db;
        _access = access;
    }

    private sealed class Transaction : IRepositoryTransaction
    {
        private readonly IDbContextTransaction _transaction;
        public Transaction(IDbContextTransaction transaction)
        {
            _transaction = transaction;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            return _transaction.CommitAsync(cancellationToken);
        }

        public ValueTask DisposeAsync()
        {
            return _transaction.DisposeAsync();
        }
    }

    public async Task<IRepositoryTransaction?> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        if (!_db.Database.IsRelational())
        {
            return null;
        }

        var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(_db, cancellationToken);
            return new Transaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)when (ex is DbUpdateConcurrencyException || ex.GetBaseException()is PostgresException { SqlState: "40001" or "40P01" })
        {
            throw new ExamPersistenceException(true, "Concurrent transaction changed the exam. Reload and retry.");
        }
        catch (DbUpdateException)
        {
            throw new ExamPersistenceException(false, "Duplicate value or related resource changed. Reload and retry.");
        }
    }

    public void AddSubject(ExamSubject subject)
    {
        _db.Add(subject);
    }

    public void AddPaper(ExamPaper paper)
    {
        _db.Add(paper);
    }

    public void AddAudit(AuditLog audit)
    {
        _db.Add(audit);
    }

    public void RemoveSubject(ExamSubject subject)
    {
        _db.Remove(subject);
    }

    public void RemovePaper(ExamPaper paper)
    {
        _db.Remove(paper);
    }

    public void RemoveQuestions(IEnumerable<ExamQuestion> questions)
    {
        _db.RemoveRange(questions);
    }

    public async Task<string?> PaperDeletionBlockerAsync(Guid paperId, CancellationToken ct)
    {
        if (await _db.Set<ExamPaperVersion>().AnyAsync(x => x.ExamPaperId == paperId, ct)) return "A sealed version exists for this paper.";
        if (await _db.ExamSchedules.AnyAsync(x => x.ExamPaperId == paperId, ct)) return "This paper is linked to an exam schedule.";
        if (await _db.Set<PracticeSession>().AnyAsync(x => x.ExamPaperId == paperId, ct)) return "This paper is linked to a practice activity.";
        if (await _db.ExamAttempts.AnyAsync(x => x.ExamPaperId == paperId, ct)) return "This paper has exam attempts.";
        if (await _db.Set<ExamPaperScenarioAudioGeneration>().AnyAsync(x => x.ExamPaperId == paperId &&
            (x.Status == "Pending" || x.Status == "Processing"), ct)) return "Scenario audio generation is still running.";
        return null;
    }

    public Task<ExamPaperScenarioAudio?> PaperScenarioAudioAsync(Guid paperId, CancellationToken ct) =>
        _db.Set<ExamPaperScenarioAudio>().AsNoTracking().SingleOrDefaultAsync(x => x.ExamPaperId == paperId, ct);

    public void EnqueueAssetCleanup(IEnumerable<(string Bucket, string ObjectKey)> assets)
    {
        foreach (var asset in assets.Distinct())
            _db.ExamAssetCleanups.Add(new ExamAssetCleanup { Bucket = asset.Bucket, ObjectKey = asset.ObjectKey });
    }

    public void TrackQuestion(ExamQuestion question)
    {
        if (_db.Entry(question).State == EntityState.Detached)
        {
            _db.Add(question);
        }
    }

    public async Task PrepareQuestionOrderAsync(ExamPaper paper, CancellationToken cancellationToken)
    {
        // Move persisted positions before assigning the final order, within the caller's transaction.
        foreach (var question in paper.Questions)
        {
            question.DisplayOrder += TemporaryOrderOffset;
        }

        if (_db.Database.IsRelational())
        {
            Touch(paper);
            await SaveAsync(cancellationToken);
        }
    }

    // Force a root UPDATE so PostgreSQL advances xmin even when only child ordering changed.
    public void Touch(ExamSubject e)
    {
        e.UpdatedAt = DateTimeOffset.UtcNow;
        if (!_db.Database.IsRelational())
        {
            e.RowVersion++;
        }

        _db.Entry(e).Property(x => x.Name).IsModified = true;
    }

    public void Touch(ExamPaper e)
    {
        if (!_db.Database.IsRelational())
        {
            e.RowVersion++;
        }

        _db.Entry(e).Property(x => x.Name).IsModified = true;
    }

    public async Task<ExamSubject?> GetSubjectAsync(Guid id, bool locked, CancellationToken cancellationToken)
    {
        var query = locked && _db.Database.IsRelational() ? _db.ExamSubjects.FromSqlInterpolated($"SELECT e.*, e.xmin FROM exam_subject e WHERE exam_subject_id={id} FOR UPDATE") : _db.ExamSubjects;
        return await ReadAsync(() => query.Include(e => e.Subject).FirstOrDefaultAsync(e => e.ExamSubjectId == id, cancellationToken));
    }

    public async Task<ExamPaper?> GetPaperAsync(Guid id, bool locked, CancellationToken cancellationToken)
    {
        if (locked)
        {
            var parent = await _db.ExamPapers.Where(e => e.ExamPaperId == id).Select(e => (Guid? )e.ExamSubjectId).FirstOrDefaultAsync(cancellationToken);
            if (parent is null)
            {
                return null;
            }

            // Always lock parent before paper; version creation and publishing share this order.
            await GetSubjectAsync(parent.Value, true, cancellationToken);
        }

        var query = locked && _db.Database.IsRelational() ? _db.ExamPapers.FromSqlInterpolated($"SELECT e.*, e.xmin FROM exam_paper e WHERE exam_paper_id={id} FOR UPDATE") : _db.ExamPapers;
        return await ReadAsync(() => query.Include(e => e.ExamSubject).ThenInclude(e => e.Subject).Include(e => e.Questions).FirstOrDefaultAsync(e => e.ExamPaperId == id, cancellationToken));
    }

    public Task<bool> TypeIsActiveAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.ExamTypes.AnyAsync(e => e.ExamTypeId == id && e.IsActive, cancellationToken);
    }

    public async Task<(List<ExamSubject> Items, int TotalCount)> GetSubjectsAsync(ExamSubjectFilter filter, CancellationToken cancellationToken)
    {
        var query = _db.ExamSubjects.AsNoTracking();
        if (_access?.EnforceQuestionOwnership == true)
        {
            query = query.Where(e => e.CreatedBy == _access.UserId);
        }

        if (filter.SubjectId.HasValue)
        {
            query = query.Where(e => e.SubjectId == filter.SubjectId);
        }

        if (filter.SemesterId.HasValue)
        {
            query = query.Where(e => e.SemesterId == filter.SemesterId);
        }

        if (filter.ExamTypeId.HasValue)
        {
            query = query.Where(e => e.ExamTypeId == filter.ExamTypeId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            query = query.Where(e => e.Name.Contains(filter.Search));
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(e => e.Status == filter.Status);
        }

        var count = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.ExamSubjectId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(cancellationToken);
        return (rows, count);
    }

    public Task<Subject?> GetBankSubjectAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.Subjects.FirstOrDefaultAsync(e => e.SubjectId == id, cancellationToken);
    }

    public Task<bool> SemesterBelongsToUniversityAsync(Guid id, Guid universityId, CancellationToken cancellationToken)
    {
        return _db.Semesters.AnyAsync(e => e.SemesterId == id && e.UniversityId == universityId, cancellationToken);
    }

    public Task<bool> HasStartedSchedulesAsync(Guid examSubjectId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return _db.ExamSchedules.AnyAsync(x => x.ExamSubjectId == examSubjectId && x.Status != ExamScheduleStatus.Cancelled && (x.OpenedAt != null || x.Status == ExamScheduleStatus.Open || x.Status == ExamScheduleStatus.Closed || x.ExamShift.StartsAt <= now), cancellationToken);
    }

    public Task<bool> HasAssignedSeatsWithoutCameraAsync(Guid examSubjectId, CancellationToken cancellationToken)
    {
        return _db.StudentExamSheets.AnyAsync(x => !x.Seat.HasCamera && x.Enrollment.Status == ExamEnrollmentStatus.Registered && x.Enrollment.ExamSchedule.ExamSubjectId == examSubjectId && x.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Cancelled && x.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Closed, cancellationToken);
    }

    public async Task<bool> HasSchedulesAsync(Guid examSubjectId, CancellationToken cancellationToken)
    {
        return await _db.ExamSchedules.AnyAsync(x => x.ExamSubjectId == examSubjectId && x.Status != ExamScheduleStatus.Cancelled, cancellationToken) ||
            await _db.Set<PracticeSession>().AnyAsync(x => x.ExamPaper.ExamSubjectId == examSubjectId && x.Status != "Cancelled", cancellationToken);
    }

    public Task<bool> HasPublishedPapersAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.ExamPapers.AnyAsync(e => e.ExamSubjectId == id && e.PublishedAt != null, cancellationToken);
    }

    public Task<bool> HasPapersAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.ExamPapers.AnyAsync(e => e.ExamSubjectId == id, cancellationToken);
    }

    public Task<bool> HasSelectedQuestionsAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.ExamQuestions.AnyAsync(e => e.ExamPaper.ExamSubjectId == id, cancellationToken);
    }

    public Task<List<ExamPaper>> GetPapersAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.ExamPapers.AsNoTracking().Include(e => e.ExamSubject).Include(e => e.Questions).Where(e => e.ExamSubjectId == id).OrderBy(e => e.PaperCode).ThenBy(e => e.Version).ToListAsync(cancellationToken);
    }

    public Task<bool> PaperCodeExistsAsync(
        Guid subjectId,
        string code,
        Guid? exceptId,
        int? version,
        CancellationToken cancellationToken
    )
    {
        return _db.ExamPapers.AnyAsync(e => e.ExamSubjectId == subjectId && e.PaperCode == code && (!exceptId.HasValue || e.ExamPaperId != exceptId) && (!version.HasValue || e.Version == version), cancellationToken);
    }

    public Task<int> GetLatestVersionAsync(Guid id, string code, CancellationToken cancellationToken)
    {
        return _db.ExamPapers.Where(e => e.ExamSubjectId == id && e.PaperCode == code).MaxAsync(e => e.Version, cancellationToken);
    }

    public Task<List<decimal>> GetPublishedTotalsAsync(Guid subjectId, Guid exceptId, CancellationToken cancellationToken)
    {
        return _db.ExamPapers.Where(e => e.ExamSubjectId == subjectId && e.PublishedAt != null && e.ExamPaperId != exceptId).Select(e => e.Questions.Sum(q => q.MaxScore)).ToListAsync(cancellationToken);
    }

    public async Task<bool> OptionIsReferencedAsync(Guid questionId, Guid optionId, CancellationToken cancellationToken = default)
    {
        var snapshots = await _db.ExamQuestions.Where(e => e.QuestionId == questionId).Select(e => e.QuestionSnapshot).ToListAsync(cancellationToken);
        foreach (var text in snapshots)
        {
            using var snapshot = JsonDocument.Parse(text);
            if (snapshot.RootElement.TryGetProperty("options", out var choices) && choices.EnumerateArray().Any(e => e.GetProperty("optionId").GetGuid() == optionId))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<T> ReadAsync<T>(Func<Task<T>> query)
    {
        try
        {
            return await query();
        }
        catch (Exception exception)when (exception.GetBaseException()is PostgresException { SqlState: "40001" or "40P01" })
        {
            throw new ExamPersistenceException(true, "Concurrent transaction changed the exam. Reload and retry.");
        }
    }
}
