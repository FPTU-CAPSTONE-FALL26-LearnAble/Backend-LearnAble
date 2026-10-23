using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class TopicRepository : GenericRepository<Topic>, ITopicRepository
{
    public TopicRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<Topic>> GetPageAsync(TopicFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: Name (topic_code is optional so it is not searched) ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(t => t.TopicName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.SubjectId.HasValue)
        {
            query = query.Where(t => t.SubjectId == filter.SubjectId.Value);
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(t => t.IsActive == filter.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "DisplayOrder" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "topicname" => isDescending ? query.OrderByDescending(t => t.TopicName) : query.OrderBy(t => t.TopicName),
            "topiccode" => isDescending ? query.OrderByDescending(t => t.TopicCode) : query.OrderBy(t => t.TopicCode),
            "createdat" => isDescending ? query.OrderByDescending(t => t.CreatedAt) : query.OrderBy(t => t.CreatedAt),
            _ => isDescending ? query.OrderByDescending(t => t.DisplayOrder) : query.OrderBy(t => t.DisplayOrder)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.TopicId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<Topic>(items, totalCount);
    }
}
