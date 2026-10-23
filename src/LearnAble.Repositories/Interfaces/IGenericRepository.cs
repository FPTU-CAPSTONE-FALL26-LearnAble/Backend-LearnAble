using System.Linq.Expressions;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IGenericRepository<T>
    where T : class
{
    Task<T?> GetByIdAsync(Guid id);
    Task<IEnumerable<T>> GetAllAsync();
    Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate);
    Task AddAsync(T entity);
    void Update(T entity);
    void Remove(T entity);
    Task<int> SaveChangesAsync();
    Task<int> SaveChangesAsync(CancellationToken ct);
    Task<T?> FindSingleAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    void Detach(T entity);
}
