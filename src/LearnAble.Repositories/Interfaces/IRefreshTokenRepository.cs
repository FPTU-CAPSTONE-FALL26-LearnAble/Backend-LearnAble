using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IRefreshTokenRepository : IAuthenticationRepository<RefreshToken>
{
    Task<IRepositoryTransaction?> BeginRotationAsync();
    Task LockUserAsync(Guid userId);
    Task SetActiveSessionAsync(Guid userId, Guid sessionId);
    Task<Guid?> FindTokenUserIdAsync(string token);
    Task<RefreshToken?> GetForRotationAsync(string token);
}
