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

    public Task LockUserAsync(Guid userId) => Context.Database.IsRelational()
        ? Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={userId} FOR UPDATE")
        : Task.CompletedTask;

    public Task<Guid?> FindTokenUserIdAsync(string token) => Context.RefreshTokens.IgnoreQueryFilters().AsNoTracking()
        .Where(t => t.Token == token).Select(t => (Guid?)t.UserId).SingleOrDefaultAsync();

    public async Task SetActiveSessionAsync(Guid userId, Guid sessionId)
    {
        if (Context.Database.IsRelational())
        {
            await Context.AppUsers.IgnoreQueryFilters().Where(u => u.UserId == userId)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.ActiveSessionId, sessionId));
            return;
        }
        await Context.SetLoginSessionAsync(userId, sessionId);
    }

    public Task<RefreshToken?> GetForRotationAsync(string token)
    {
        if (!Context.Database.IsRelational())
        {
            return FindSingleAsync(refresh => refresh.Token == token);
        }

        return Context.RefreshTokens.FromSqlInterpolated($"SELECT * FROM \"RefreshTokens\" WHERE \"Token\"={token} FOR UPDATE").IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync();
    }
}
