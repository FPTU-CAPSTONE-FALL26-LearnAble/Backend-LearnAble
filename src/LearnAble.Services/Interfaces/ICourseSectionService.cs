using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ICourseSectionService
{
    Task<PagedResult<CourseSectionDto>> GetAllAsync(CourseSectionQueryParameters queryParameters);
    Task<CourseSectionDto?> GetByIdAsync(Guid id);
    Task<CourseSectionDto> CreateAsync(CreateCourseSectionRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateCourseSectionRequest request);
    Task<bool> OpenAsync(Guid id);
    Task<bool> CloseAsync(Guid id);
    Task<bool> CancelAsync(Guid id);
}
