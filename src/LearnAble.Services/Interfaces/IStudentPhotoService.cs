using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IStudentPhotoService
{
    Task<StudentPhotoDto> GetAsync(Guid studentId, CancellationToken ct);
    Task<StudentPhotoDto> SetAsync(Guid studentId, Guid? revision, string fileName, Stream file, CancellationToken ct);
    Task DeleteAsync(Guid studentId, Guid revision, CancellationToken ct);
}
