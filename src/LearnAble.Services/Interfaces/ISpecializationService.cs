using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ISpecializationService
{
    Task<PagedResult<SpecializationDto>> GetAllAsync(SpecializationQueryParameters queryParameters);
    Task<SpecializationDto?> GetByIdAsync(Guid id);
    Task<SpecializationDto> CreateAsync(CreateSpecializationRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateSpecializationRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
}
