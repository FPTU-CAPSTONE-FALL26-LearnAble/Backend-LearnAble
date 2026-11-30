using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IGoogleAuthRepository
{
    Task AddChallengeAsync(GoogleAuthChallenge challenge, DateTimeOffset now, CancellationToken ct);
    Task<bool> ConsumeChallengeAsync(string nonceHash, Guid? userId, DateTimeOffset now, CancellationToken ct);
    Task<Guid?> FindUserIdAsync(string subject, CancellationToken ct);
    Task<bool> TryLinkAsync(Guid userId, string subject, CancellationToken ct);
}
