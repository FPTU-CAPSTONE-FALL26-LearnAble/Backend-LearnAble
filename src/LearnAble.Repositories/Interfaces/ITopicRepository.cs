using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ITopicRepository : IGenericRepository<Topic>
{
    Task<Page<Topic>> GetPageAsync(TopicFilter filter, CancellationToken ct = default);
}
