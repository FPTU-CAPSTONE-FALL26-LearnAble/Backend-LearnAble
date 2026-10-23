namespace LearnAble.BE.Repositories.Interfaces;

public interface IRepositoryTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}
