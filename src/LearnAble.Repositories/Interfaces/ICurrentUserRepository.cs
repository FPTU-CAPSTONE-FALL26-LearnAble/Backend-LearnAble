using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ICurrentUserRepository
{
    Task<CurrentUserDetails?> GetAsync(Guid userId, CancellationToken ct);
}
