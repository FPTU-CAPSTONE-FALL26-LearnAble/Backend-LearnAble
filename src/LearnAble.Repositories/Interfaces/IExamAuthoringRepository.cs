using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Interfaces;

public record ExamSubjectFilter(Guid? SubjectId, Guid? SemesterId, Guid? ExamTypeId, string? Search,
    ExamSubjectStatus? Status, int PageNumber, int PageSize);
public record ExamBankFilter(Guid SubjectId, Guid? TopicId, QuestionType? QuestionType, QuestionDifficulty? Difficulty, string? Search);
public record ExamBankQuestion(Question Question, List<QuestionOption> Options, QuestionAudio? Audio, List<QuestionOptionAudio> OptionAudios);

public interface IExamTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}

/// <summary>Persistence failure independent of EF/Npgsql. Concurrency failures require a fresh ETag.</summary>
public sealed class ExamPersistenceException(bool concurrency, string message) : Exception(message)
{
    public bool IsConcurrency { get; } = concurrency;
}

public interface IExamAuthoringRepository : IGenericRepository<ExamSubject>
{
    Task<IExamTransaction?> BeginTransactionAsync(CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    void AddEntity<T>(T entity) where T : class;
    void RemoveEntity<T>(T entity) where T : class;
    void RemoveQuestions(IEnumerable<ExamQuestion> questions);
    void TrackQuestion(ExamQuestion question);
    Task PrepareQuestionOrderAsync(ExamPaper paper, CancellationToken ct);
    void Touch(ExamSubject subject);
    void Touch(ExamPaper paper);
    Task<ExamSubject?> GetSubjectAsync(Guid id, bool locked, CancellationToken ct);
    Task<ExamPaper?> GetPaperAsync(Guid id, bool locked, CancellationToken ct);
    Task<List<ExamType>> GetTypesAsync(bool includeInactive, CancellationToken ct);
    Task<ExamType?> GetTypeAsync(Guid id, CancellationToken ct);
    Task<bool> TypeCodeExistsAsync(string code, Guid exceptId, CancellationToken ct);
    Task<bool> TypeIsUsedAsync(Guid id, CancellationToken ct);
    Task<bool> TypeIsActiveAsync(Guid id, CancellationToken ct);
    Task<(List<ExamSubject> Items, int TotalCount)> GetSubjectsAsync(ExamSubjectFilter filter, CancellationToken ct);
    Task<Subject?> GetBankSubjectAsync(Guid id, CancellationToken ct);
    Task<bool> SemesterBelongsToUniversityAsync(Guid semesterId, Guid universityId, CancellationToken ct);
    Task<bool> HasPublishedPapersAsync(Guid subjectId, CancellationToken ct);
    Task<bool> HasPapersAsync(Guid subjectId, CancellationToken ct);
    Task<bool> HasSelectedQuestionsAsync(Guid subjectId, CancellationToken ct);
    Task<List<ExamPaper>> GetPapersAsync(Guid subjectId, CancellationToken ct);
    Task<bool> PaperCodeExistsAsync(Guid subjectId, string code, Guid? exceptId, int? version, CancellationToken ct);
    Task<int> GetLatestVersionAsync(Guid subjectId, string code, CancellationToken ct);
    Task<List<decimal>> GetPublishedTotalsAsync(Guid subjectId, Guid exceptId, CancellationToken ct);
    Task<ExamBankQuestion?> GetBankQuestionAsync(Guid id, CancellationToken ct);
    Task<List<Guid>> GetBankQuestionIdsAsync(ExamBankFilter filter, CancellationToken ct);
    Task<decimal> GetDefaultScoreAsync(Guid id, CancellationToken ct);
    Task<bool> QuestionIsActiveAsync(Guid id, CancellationToken ct);
    Task<bool> OptionIsReferencedAsync(Guid questionId, Guid optionId, CancellationToken ct = default);
}
