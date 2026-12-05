using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IStudentPhotoRepository
{
    Task<AccountImportPhoto?> UploadAsync(Guid id, CancellationToken ct);
    Task<StudentProfile?> StudentAsync(Guid id, CancellationToken ct);
    Task<bool> CanReadForExamAsync(Guid studentId, Guid actorId, string role, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginAsync(CancellationToken ct);
    void AddUpload(AccountImportPhoto upload);
    void AddPhoto(StudentPhoto photo);
    void RemovePhoto(StudentPhoto photo);
    void Audit(Guid actor, Guid university, Guid student, string action);
    Task SaveAsync(CancellationToken ct);
    void Clear();
}
