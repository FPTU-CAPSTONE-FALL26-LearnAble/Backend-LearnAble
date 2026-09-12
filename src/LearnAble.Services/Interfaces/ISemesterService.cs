using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ISemesterService
{
    Task<PagedResult<SemesterDto>> GetAllAsync(SemesterQueryParameters queryParameters);
    Task<SemesterDto?> GetByIdAsync(Guid id);
    Task<SemesterDto> CreateAsync(CreateSemesterRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateSemesterRequest request);
    Task<bool> StartAsync(Guid id);
    Task<bool> CloseAsync(Guid id);
}
