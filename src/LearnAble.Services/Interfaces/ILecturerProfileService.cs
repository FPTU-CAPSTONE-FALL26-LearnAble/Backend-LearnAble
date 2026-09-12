using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ILecturerProfileService
{
    Task<PagedResult<LecturerProfileDto>> GetAllAsync(LecturerProfileQueryParameters queryParameters);
    Task<LecturerProfileDto?> GetByIdAsync(Guid id);
    Task<LecturerProfileDto> CreateAsync(CreateLecturerProfileRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateLecturerProfileRequest request);
    Task<bool> DeleteAsync(Guid id);
}
