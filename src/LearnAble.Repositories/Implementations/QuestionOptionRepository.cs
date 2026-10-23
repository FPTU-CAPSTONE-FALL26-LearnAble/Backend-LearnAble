using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class QuestionOptionRepository : GenericRepository<QuestionOption>, IQuestionOptionRepository
{
    public QuestionOptionRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<QuestionOption>> GetPageAsync(QuestionOptionFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: Content ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(o => o.Content.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.QuestionId.HasValue)
        {
            query = query.Where(o => o.QuestionId == filter.QuestionId.Value);
        }

        if (filter.IsCorrect.HasValue)
        {
            query = query.Where(o => o.IsCorrect == filter.IsCorrect.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "DisplayOrder" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "content" => isDescending ? query.OrderByDescending(o => o.Content) : query.OrderBy(o => o.Content),
            "createdat" => isDescending ? query.OrderByDescending(o => o.CreatedAt) : query.OrderBy(o => o.CreatedAt),
            _ => isDescending ? query.OrderByDescending(o => o.DisplayOrder) : query.OrderBy(o => o.DisplayOrder)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.OptionId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<QuestionOption>(items, totalCount);
    }
}
