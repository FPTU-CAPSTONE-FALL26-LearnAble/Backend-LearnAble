using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ICurriculumService
{
    Task<PagedResult<CurriculumDto>> GetAllAsync(CurriculumQueryParameters queryParameters);
    Task<CurriculumDto?> GetByIdAsync(Guid id);
    Task<CurriculumDto> CreateAsync(CreateCurriculumRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateCurriculumRequest request);
    Task<bool> ArchiveAsync(Guid id);
    Task<bool> ApproveAsync(Guid id, Guid approvedBy);
}
