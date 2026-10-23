using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IUniversityService
{
    Task<PagedResult<UniversityDto>> GetAllAsync(UniversityQueryParameters queryParameters);
    Task<UniversityDto?> GetByIdAsync(Guid id);
    Task<UniversityDto> CreateAsync(CreateUniversityRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateUniversityRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
    Task<PagedResult<UniversityLookupDto>> GetPublicLookupAsync(int pageNumber, int pageSize);
}
