using System.Linq.Expressions;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    private readonly LearnAbleDbContext _context;
    private readonly DbSet<T> _dbSet;

    public GenericRepository(LearnAbleDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public async Task<T?> GetByIdAsync(Guid id)
    {
        // FindAsync can return an already tracked entity without applying query filters.
        var key = _context.Model.FindEntityType(typeof(T))!.FindPrimaryKey()!.Properties[0].Name;
        return await GetQueryable().FirstOrDefaultAsync(entity => EF.Property<Guid>(entity, key) == id);
    }

    public async Task<IEnumerable<T>> GetAllAsync() => await GetQueryable().ToListAsync();

    public async Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        await GetQueryable().Where(predicate).ToListAsync();
    public virtual IQueryable<T> GetQueryable() => _dbSet.AsQueryable();
    public async Task AddAsync(T entity) => await _dbSet.AddAsync(entity);

    public void Update(T entity) => _dbSet.Update(entity);

    public void Remove(T entity) => _dbSet.Remove(entity);

    public async Task<int> SaveChangesAsync() => await _context.SaveChangesAsync();
}
