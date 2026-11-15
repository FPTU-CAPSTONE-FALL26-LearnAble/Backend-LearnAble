using System.Linq.Expressions;
using LearnAble.BE.Repositories.Exceptions;
using Npgsql;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    protected readonly LearnAbleDbContext Context;
    private readonly DbSet<T> _dbSet;

    public GenericRepository(LearnAbleDbContext context)
    {
        Context = context;
        _dbSet = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(Guid id)
    {
        // FindAsync can return an already tracked entity without applying query filters.
        var key = Context.Model.FindEntityType(typeof(T))!.FindPrimaryKey()!.Properties[0].Name;
        return await GetQueryable().FirstOrDefaultAsync(entity => EF.Property<Guid>(entity, key) == id);
    }

    public async Task<IEnumerable<T>> GetAllAsync()
    {
        return await GetQueryable().ToListAsync();
    }

    public async Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate)
    {
        return await GetQueryable().Where(predicate).ToListAsync();
    }

    public virtual IQueryable<T> GetQueryable()
    {
        return _dbSet.AsQueryable();
    }

    public async Task AddAsync(T entity)
    {
        await _dbSet.AddAsync(entity);
    }

    public void Update(T entity)
    {
        _dbSet.Update(entity);
    }

    public void Remove(T entity)
    {
        _dbSet.Remove(entity);
    }

    public async Task<int> SaveChangesAsync()
    {
        return await SaveChangesAsync(CancellationToken.None);
    }

    public async Task<int> SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            return await Context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new RepositoryException(PersistenceFailure.Concurrency, inner: exception);
        }
        catch (Exception exception) when (exception.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
        {
            throw new RepositoryException(PersistenceFailure.Concurrency, inner: exception);
        }
        catch (DbUpdateException exception)
        {
            var postgres = exception.GetBaseException() as PostgresException;
            var failure = postgres?.SqlState switch
            {
                PostgresErrorCodes.UniqueViolation => PersistenceFailure.UniqueConstraint,
                PostgresErrorCodes.ForeignKeyViolation => PersistenceFailure.ForeignKey,
                PostgresErrorCodes.CheckViolation or PostgresErrorCodes.NotNullViolation or PostgresErrorCodes.StringDataRightTruncation or PostgresErrorCodes.NumericValueOutOfRange or PostgresErrorCodes.InvalidTextRepresentation => PersistenceFailure.CheckConstraint,
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => PersistenceFailure.Concurrency,
                _ => PersistenceFailure.Storage
            };
            throw new RepositoryException(failure, postgres?.ConstraintName, exception);
        }
    }

    public Task<T?> FindSingleAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        return GetQueryable().SingleOrDefaultAsync(predicate, ct);
    }

    public void Detach(T entity)
    {
        Context.Entry(entity).State = EntityState.Detached;
    }
}
