using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IRefreshTokenRepository : IAuthenticationRepository<RefreshToken>
{
    Task<IRepositoryTransaction?> BeginRotationAsync();
    Task<RefreshToken?> GetForRotationAsync(string token);
}
