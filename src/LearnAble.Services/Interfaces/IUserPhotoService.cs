using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IUserPhotoService
{
    Task<UserPhotoDto> GetAsync(Guid userId, CancellationToken ct, bool studentOnly = false);
    Task<UserPhotoDto> SetAsync(Guid userId, Guid? revision, string fileName, Stream file, CancellationToken ct, bool studentOnly = false);
    Task DeleteAsync(Guid userId, Guid revision, CancellationToken ct, bool studentOnly = false);
}
