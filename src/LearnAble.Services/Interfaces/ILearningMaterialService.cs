using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ILearningMaterialService
{
    Task<PagedResult<LearningMaterialDto>> GetAllAsync(LearningMaterialQueryParameters queryParameters);
    Task<LearningMaterialDto?> GetByIdAsync(Guid id);
    Task<LearningMaterialDto> CreateAsync(CreateLearningMaterialRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateLearningMaterialRequest request);
    Task<bool> PublishAsync(Guid id);
    Task<bool> ArchiveAsync(Guid id);
}
