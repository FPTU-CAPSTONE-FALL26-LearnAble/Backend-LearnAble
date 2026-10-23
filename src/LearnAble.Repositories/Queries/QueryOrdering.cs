using System.Linq.Expressions;

namespace LearnAble.BE.Repositories.Queries;

internal static class QueryOrdering
{
    public static IOrderedQueryable<T> OrderByStable<T>(this IQueryable<T> query, Expression<Func<T, Guid>> key)
    {
        return query is IOrderedQueryable<T> ordered ? ordered.ThenBy(key) : query.OrderBy(key);
    }
}
