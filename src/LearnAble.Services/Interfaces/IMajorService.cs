using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IMajorService
{
    Task<PagedResult<MajorDto>> GetAllAsync(MajorQueryParameters queryParameters);
    Task<MajorDto?> GetByIdAsync(Guid id);
    Task<MajorDto> CreateAsync(CreateMajorRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateMajorRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
}
