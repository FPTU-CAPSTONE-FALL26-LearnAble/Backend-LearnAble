using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IQuestionRepository : IGenericRepository<Question>
{
    Task<Page<Question>> GetPageAsync(QuestionFilter filter, CancellationToken ct = default);
    Task<Question?> GetWithOptionsAsync(Guid id);
    Task<bool> HasScheduledExamReferenceAsync(Guid questionId, CancellationToken cancellationToken);
    Task<ExamType?> GetExamTypeAsync(Guid examTypeId);
    Task<bool> HasPaperReferencesAsync(Guid questionId);
    Task<bool> QuestionMatchesExamTypeAsync(Guid questionId, Guid examTypeId, CancellationToken cancellationToken, LearnAble.BE.Repositories.Enums.QuestionPurpose? purpose = null);
    Task<bool> HasOptionsAsync(Guid id);
    Task<BankQuestionData?> GetBankQuestionAsync(Guid id, CancellationToken ct);
    Task<List<BankQuestionData>> GetBankQuestionsAsync(QuestionBankFilter filter, CancellationToken ct);
    Task<decimal> GetDefaultScoreAsync(Guid id, CancellationToken ct);
    Task<bool> QuestionIsActiveAsync(Guid id, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginApprovalAsync(CancellationToken cancellationToken);
    void UpdateApprovalState(Question question);
}
