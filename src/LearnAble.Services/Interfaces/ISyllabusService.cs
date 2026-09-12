using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ISyllabusService
{
    Task<PagedResult<SyllabusDto>> GetAllAsync(SyllabusQueryParameters queryParameters);
    Task<SyllabusDto?> GetByIdAsync(Guid id);
    Task<SyllabusDto> CreateAsync(CreateSyllabusRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateSyllabusRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
}
