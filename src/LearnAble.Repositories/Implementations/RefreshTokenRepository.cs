using System.Data;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class RefreshTokenRepository : AuthenticationRepository<RefreshToken>, IRefreshTokenRepository
{
    public RefreshTokenRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<IRepositoryTransaction?> BeginRotationAsync()
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }

        // ReadCommitted plus the row lock ensures a waiting request sees the committed revoked flag.
        return new RepositoryTransaction(await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted));
    }

    public Task<RefreshToken?> GetForRotationAsync(string token)
    {
        if (!Context.Database.IsRelational())
        {
            return FindSingleAsync(refresh => refresh.Token == token);
        }

        return Context.RefreshTokens.FromSqlInterpolated($"SELECT * FROM \"RefreshTokens\" WHERE \"Token\"={token} FOR UPDATE").IgnoreQueryFilters().SingleOrDefaultAsync();
    }
}
