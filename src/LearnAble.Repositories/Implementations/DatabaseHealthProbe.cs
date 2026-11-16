using LearnAble.BE.Repositories.Interfaces;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class DatabaseHealthProbe(LearnAbleDbContext context) : IDatabaseHealthProbe
{
    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => context.Database.CanConnectAsync(cancellationToken);
}
