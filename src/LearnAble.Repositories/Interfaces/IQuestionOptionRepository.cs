using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IQuestionOptionRepository : IGenericRepository<QuestionOption>
{
    Task<Page<QuestionOption>> GetPageAsync(QuestionOptionFilter filter, CancellationToken ct = default);
}
