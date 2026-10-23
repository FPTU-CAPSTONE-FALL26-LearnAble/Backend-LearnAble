using System.Data;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamAuthoringRepository(LearnAbleDbContext db) : GenericRepository<ExamSubject>(db), IExamAuthoringRepository
{
    private sealed class Transaction(IDbContextTransaction transaction) : IExamTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public async Task<IExamTransaction?> BeginTransactionAsync(CancellationToken ct) => db.Database.IsRelational()
        ? new Transaction(await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)) : null;

    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException || ex.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
        { throw new ExamPersistenceException(true, "Concurrent transaction changed the exam. Reload and retry."); }
        catch (DbUpdateException)
        { throw new ExamPersistenceException(false, "Duplicate value or related resource changed. Reload and retry."); }
    }

    public void AddEntity<T>(T entity) where T : class => db.Add(entity);
    public void RemoveEntity<T>(T entity) where T : class => db.Remove(entity);
    public void RemoveQuestions(IEnumerable<ExamQuestion> questions) => db.RemoveRange(questions);
    public void TrackQuestion(ExamQuestion question)
    { if (db.Entry(question).State == EntityState.Detached) db.Add(question); }
    public async Task PrepareQuestionOrderAsync(ExamPaper paper, CancellationToken ct)
    {
        // Move persisted positions before assigning the final order, within the caller's transaction.
        foreach (var question in paper.Questions) question.DisplayOrder += 1000000;
        if (db.Database.IsRelational()) { Touch(paper); await SaveAsync(ct); }
    }
    public void Touch(ExamSubject e)
    { e.UpdatedAt = DateTimeOffset.UtcNow; if (!db.Database.IsRelational()) e.RowVersion++; db.Entry(e).Property(x => x.Name).IsModified = true; }
    public void Touch(ExamPaper e)
    { if (!db.Database.IsRelational()) e.RowVersion++; db.Entry(e).Property(x => x.Name).IsModified = true; }

    public async Task<ExamSubject?> GetSubjectAsync(Guid id, bool locked, CancellationToken ct)
    {
        var query = locked && db.Database.IsRelational()
            ? db.ExamSubjects.FromSqlInterpolated($"SELECT e.*, e.xmin FROM exam_subject e WHERE exam_subject_id={id} FOR UPDATE") : db.ExamSubjects;
        return await query.Include(e => e.Subject).FirstOrDefaultAsync(e => e.ExamSubjectId == id, ct);
    }
    public async Task<ExamPaper?> GetPaperAsync(Guid id, bool locked, CancellationToken ct)
    {
        if (locked)
        {
            var parent = await db.ExamPapers.Where(e => e.ExamPaperId == id).Select(e => (Guid?)e.ExamSubjectId).FirstOrDefaultAsync(ct);
            if (parent is null) return null;
            // Always lock parent before paper; version creation and publishing share this order.
            await GetSubjectAsync(parent.Value, true, ct);
        }
        var query = locked && db.Database.IsRelational()
            ? db.ExamPapers.FromSqlInterpolated($"SELECT e.*, e.xmin FROM exam_paper e WHERE exam_paper_id={id} FOR UPDATE") : db.ExamPapers;
        return await query.Include(e => e.ExamSubject).ThenInclude(e => e.Subject).Include(e => e.Questions)
            .FirstOrDefaultAsync(e => e.ExamPaperId == id, ct);
    }
    public Task<List<ExamType>> GetTypesAsync(bool includeInactive, CancellationToken ct) => db.ExamTypes.AsNoTracking()
        .Where(e => includeInactive || e.IsActive).OrderBy(e => e.Code).ToListAsync(ct);
    public Task<ExamType?> GetTypeAsync(Guid id, CancellationToken ct) => db.ExamTypes.FirstOrDefaultAsync(e => e.Id == id, ct);
    public Task<bool> TypeCodeExistsAsync(string code, Guid exceptId, CancellationToken ct) => db.ExamTypes.AnyAsync(e => e.Code == code && e.Id != exceptId, ct);
    // EXAM_TYPE is a global catalog. Deletion must check references in all universities.
    public Task<bool> TypeIsUsedAsync(Guid id, CancellationToken ct) => db.ExamSubjects.IgnoreQueryFilters().AnyAsync(e => e.ExamTypeId == id, ct);
    public Task<bool> TypeIsActiveAsync(Guid id, CancellationToken ct) => db.ExamTypes.AnyAsync(e => e.Id == id && e.IsActive, ct);
    public async Task<(List<ExamSubject> Items, int TotalCount)> GetSubjectsAsync(ExamSubjectFilter filter, CancellationToken ct)
    {
        var query = db.ExamSubjects.AsNoTracking();
        if (filter.SubjectId.HasValue) query = query.Where(e => e.SubjectId == filter.SubjectId);
        if (filter.SemesterId.HasValue) query = query.Where(e => e.SemesterId == filter.SemesterId);
        if (filter.ExamTypeId.HasValue) query = query.Where(e => e.ExamTypeId == filter.ExamTypeId);
        if (!string.IsNullOrWhiteSpace(filter.Search)) query = query.Where(e => e.Name.Contains(filter.Search));
        if (filter.Status.HasValue) query = query.Where(e => e.Status == filter.Status);
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.ExamSubjectId)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return (rows, count);
    }
    public Task<Subject?> GetBankSubjectAsync(Guid id, CancellationToken ct) => db.Subjects.FirstOrDefaultAsync(e => e.SubjectId == id, ct);
    public Task<bool> SemesterBelongsToUniversityAsync(Guid id, Guid universityId, CancellationToken ct) => db.Semesters.AnyAsync(e => e.SemesterId == id && e.UniversityId == universityId, ct);
    public Task<bool> HasPublishedPapersAsync(Guid id, CancellationToken ct) => db.ExamPapers.AnyAsync(e => e.ExamSubjectId == id && e.PublishedAt != null, ct);
    public Task<bool> HasPapersAsync(Guid id, CancellationToken ct) => db.ExamPapers.AnyAsync(e => e.ExamSubjectId == id, ct);
    public Task<bool> HasSelectedQuestionsAsync(Guid id, CancellationToken ct) => db.ExamQuestions.AnyAsync(e => e.ExamPaper.ExamSubjectId == id, ct);
    public Task<List<ExamPaper>> GetPapersAsync(Guid id, CancellationToken ct) => db.ExamPapers.AsNoTracking().Include(e => e.Questions)
        .Where(e => e.ExamSubjectId == id).OrderBy(e => e.PaperCode).ThenBy(e => e.Version).ToListAsync(ct);
    public Task<bool> PaperCodeExistsAsync(Guid subjectId, string code, Guid? exceptId, int? version, CancellationToken ct) => db.ExamPapers
        .AnyAsync(e => e.ExamSubjectId == subjectId && e.PaperCode == code && (!exceptId.HasValue || e.ExamPaperId != exceptId) && (!version.HasValue || e.Version == version), ct);
    public Task<int> GetLatestVersionAsync(Guid id, string code, CancellationToken ct) => db.ExamPapers.Where(e => e.ExamSubjectId == id && e.PaperCode == code).MaxAsync(e => e.Version, ct);
    public Task<List<decimal>> GetPublishedTotalsAsync(Guid id, Guid exceptId, CancellationToken ct) => db.ExamPapers
        .Where(e => e.ExamSubjectId == id && e.PublishedAt != null && e.ExamPaperId != exceptId).Select(e => e.Questions.Sum(q => q.MaxScore)).ToListAsync(ct);
    public async Task<ExamBankQuestion?> GetBankQuestionAsync(Guid id, CancellationToken ct)
    {
        var question = await db.Questions.Include(e => e.Topic).ThenInclude(e => e.Subject).FirstOrDefaultAsync(e => e.QuestionId == id, ct);
        if (question is null) return null;
        var options = await db.QuestionOptions.Where(e => e.QuestionId == id).OrderBy(e => e.DisplayOrder).ToListAsync(ct);
        var audio = await db.QuestionAudios.AsNoTracking().FirstOrDefaultAsync(e => e.QuestionId == id, ct);
        var ids = options.Select(e => e.OptionId).ToList();
        var audios = await db.QuestionOptionAudios.AsNoTracking().Where(e => ids.Contains(e.OptionId)).ToListAsync(ct);
        return new(question, options, audio, audios);
    }
    public Task<List<Guid>> GetBankQuestionIdsAsync(ExamBankFilter filter, CancellationToken ct)
    {
        var query = db.Questions.AsNoTracking().Where(e => e.Topic.SubjectId == filter.SubjectId && e.Status == QuestionStatus.Active);
        if (filter.TopicId.HasValue) query = query.Where(e => e.TopicId == filter.TopicId);
        if (filter.QuestionType.HasValue) query = query.Where(e => e.QuestionType == filter.QuestionType);
        if (filter.Difficulty.HasValue) query = query.Where(e => e.Difficulty == filter.Difficulty);
        if (!string.IsNullOrWhiteSpace(filter.Search)) query = query.Where(e => e.Content.Contains(filter.Search));
        return query.OrderBy(e => e.CreatedAt).ThenBy(e => e.QuestionId).Select(e => e.QuestionId).ToListAsync(ct);
    }
    public Task<decimal> GetDefaultScoreAsync(Guid id, CancellationToken ct) => db.Questions.Where(e => e.QuestionId == id).Select(e => e.DefaultScore).SingleAsync(ct);
    public Task<bool> QuestionIsActiveAsync(Guid id, CancellationToken ct) => db.Questions.AnyAsync(e => e.QuestionId == id && e.Status == QuestionStatus.Active, ct);
    public async Task<bool> OptionIsReferencedAsync(Guid questionId, Guid optionId, CancellationToken ct = default)
    {
        var snapshots = await db.ExamQuestions.Where(e => e.QuestionId == questionId).Select(e => e.QuestionSnapshot).ToListAsync(ct);
        foreach (var text in snapshots)
        {
            using var snapshot = JsonDocument.Parse(text);
            if (snapshot.RootElement.TryGetProperty("options", out var choices) && choices.EnumerateArray().Any(e => e.GetProperty("optionId").GetGuid() == optionId)) return true;
        }
        return false;
    }
}
