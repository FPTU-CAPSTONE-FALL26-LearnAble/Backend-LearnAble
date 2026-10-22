using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ILearningMaterialService
{
    Task<PagedResult<LearningMaterialDto>> GetAllAsync(LearningMaterialQueryParameters queryParameters);
    Task<LearningMaterialDto?> GetByIdAsync(Guid id);
    Task<LearningMaterialDto> CreateAsync(CreateLearningMaterialRequest request, string fileName, Stream data, CancellationToken ct = default);
    Task<LearnAble.BE.Services.Materials.MaterialFileResult> ReplaceFileAsync(Guid id, string fileName, Stream data, CancellationToken ct = default);
    Task<LearnAble.BE.Services.Materials.MaterialFileLink> GetFileAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> UpdateAsync(Guid id, UpdateLearningMaterialRequest request);
    Task<bool> PublishAsync(Guid id);
    Task<bool> ArchiveAsync(Guid id);
}
