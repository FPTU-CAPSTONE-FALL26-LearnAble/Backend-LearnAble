using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IUserRepository : IGenericRepository<AppUser>
{
    void AddCredentialEmail(CredentialEmail email);
    Task<Page<AppUser>> GetPageAsync(UserFilter filter, CancellationToken ct = default);
}
