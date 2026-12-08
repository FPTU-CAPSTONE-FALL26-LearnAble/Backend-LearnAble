using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamAuthoringRepository : IGenericRepository<ExamSubject>
{
    Task<IRepositoryTransaction?> BeginTransactionAsync(CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    void AddSubject(ExamSubject subject);
    void AddPaper(ExamPaper paper);
    void AddAudit(AuditLog audit);
    void RemoveSubject(ExamSubject subject);
    void RemovePaper(ExamPaper paper);
    void RemoveQuestions(IEnumerable<ExamQuestion> questions);
    Task<string?> PaperDeletionBlockerAsync(Guid paperId, CancellationToken ct);
    Task<ExamPaperScenarioAudio?> PaperScenarioAudioAsync(Guid paperId, CancellationToken ct);
    void EnqueueAssetCleanup(IEnumerable<(string Bucket, string ObjectKey)> assets);
    void TrackQuestion(ExamQuestion question);
    Task PrepareQuestionOrderAsync(ExamPaper paper, CancellationToken ct);
    void Touch(ExamSubject subject);
    void Touch(ExamPaper paper);
    Task<ExamSubject?> GetSubjectAsync(Guid id, bool locked, CancellationToken ct);
    Task<ExamPaper?> GetPaperAsync(Guid id, bool locked, CancellationToken ct);
    Task<bool> TypeIsActiveAsync(Guid id, CancellationToken ct);
    Task<(List<ExamSubject> Items, int TotalCount)> GetSubjectsAsync(ExamSubjectFilter filter, CancellationToken ct);
    Task<Subject?> GetBankSubjectAsync(Guid id, CancellationToken ct);
    Task<bool> SemesterBelongsToUniversityAsync(Guid semesterId, Guid universityId, CancellationToken ct);
    Task<bool> HasStartedSchedulesAsync(Guid examSubjectId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> HasAssignedSeatsWithoutCameraAsync(Guid examSubjectId, CancellationToken cancellationToken);
    Task<bool> HasSchedulesAsync(Guid examSubjectId, CancellationToken ct);
    Task<bool> HasPublishedPapersAsync(Guid subjectId, CancellationToken ct);
    Task<bool> HasPapersAsync(Guid subjectId, CancellationToken ct);
    Task<bool> HasSelectedQuestionsAsync(Guid subjectId, CancellationToken ct);
    Task<List<ExamPaper>> GetPapersAsync(Guid subjectId, CancellationToken ct);
    Task<bool> PaperCodeExistsAsync(Guid subjectId, string code, Guid? exceptId, int? version, CancellationToken ct);
    Task<int> GetLatestVersionAsync(Guid subjectId, string code, CancellationToken ct);
    Task<List<decimal>> GetPublishedTotalsAsync(Guid subjectId, Guid exceptId, CancellationToken ct);
    Task<bool> OptionIsReferencedAsync(Guid questionId, Guid optionId, CancellationToken ct = default);
}
