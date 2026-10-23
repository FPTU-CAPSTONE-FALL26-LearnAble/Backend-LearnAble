using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Exceptions;
using Npgsql;
using Microsoft.EntityFrameworkCore.Storage;

namespace LearnAble.BE.Repositories.Implementations;

internal sealed class RepositoryTransaction : IRepositoryTransaction
{
    private readonly IDbContextTransaction _transaction;

    public RepositoryTransaction(IDbContextTransaction transaction)
    {
        _transaction = transaction;
    }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        return CommitCoreAsync(cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        return _transaction.DisposeAsync();
    }

    private async Task CommitCoreAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
        {
            throw new RepositoryException(PersistenceFailure.Concurrency, inner: exception);
        }
    }
}
