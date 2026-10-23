using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IStudentProfileService
{
    Task<PagedResult<StudentProfileDto>> GetAllAsync(StudentProfileQueryParameters queryParameters);
    Task<StudentProfileDto?> GetByIdAsync(Guid id);
    Task<StudentProfileDto> CreateAsync(CreateStudentProfileRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateStudentProfileRequest request);
    Task<bool> ChangeEnrollmentStatusAsync(Guid id, EnrollmentStatus status);
    Task<bool> DeleteAsync(Guid id);
    Task<StudentPreferencesDto?> GetPreferencesAsync(Guid userId);
    Task<bool> UpdatePreferencesAsync(Guid userId, StudentPreferencesDto request);
}
