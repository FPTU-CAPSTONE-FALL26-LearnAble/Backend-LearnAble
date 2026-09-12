using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ISubjectService
{
    Task<PagedResult<SubjectDto>> GetAllAsync(SubjectQueryParameters queryParameters);
    Task<SubjectDto?> GetByIdAsync(Guid id);
    Task<SubjectDto> CreateAsync(CreateSubjectRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateSubjectRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
}
