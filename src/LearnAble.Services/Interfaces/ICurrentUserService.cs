using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ICurrentUserService
{
    Task<CurrentUserDto?> GetAsync(CancellationToken ct);
}
