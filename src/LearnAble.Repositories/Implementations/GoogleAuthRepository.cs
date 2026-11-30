using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class GoogleAuthRepository(LearnAbleDbContext context) : IGoogleAuthRepository
{
    public async Task AddChallengeAsync(GoogleAuthChallenge challenge, DateTimeOffset now, CancellationToken ct)
    {
        await context.Set<GoogleAuthChallenge>().Where(row => row.ExpiresAt <= now).ExecuteDeleteAsync(ct);
        // Login challenges are created before a university is known.
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO google_auth_challenge (nonce_hash, user_id, expires_at) VALUES ({challenge.NonceHash}, {challenge.UserId}, {challenge.ExpiresAt})", ct);
    }

    public async Task<bool> ConsumeChallengeAsync(string nonceHash, Guid? userId, DateTimeOffset now, CancellationToken ct)
    {
        return await context.Set<GoogleAuthChallenge>()
            .Where(row => row.NonceHash == nonceHash && row.UserId == userId && row.ExpiresAt > now)
            .ExecuteDeleteAsync(ct) == 1;
    }

    // Pre-login lookup returns only the local account ID for a verified Google subject.
    public Task<Guid?> FindUserIdAsync(string subject, CancellationToken ct) =>
        context.Set<GoogleAccountLink>().AsNoTracking().Where(link => link.Subject == subject)
            .Select(link => (Guid?)link.UserId).SingleOrDefaultAsync(ct);

    public async Task<bool> TryLinkAsync(Guid userId, string subject, CancellationToken ct)
    {
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO google_account_link (user_id, subject) VALUES ({userId}, {subject}) ON CONFLICT DO NOTHING", ct);
        return await FindUserIdAsync(subject, ct) == userId;
    }
}
