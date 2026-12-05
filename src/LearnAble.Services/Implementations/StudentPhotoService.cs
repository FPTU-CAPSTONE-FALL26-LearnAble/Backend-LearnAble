using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class StudentPhotoService(IStudentPhotoRepository repository, IUniversityAccessContext actor,
    IStudentPhotoStorage storage, IOptions<StudentPhotoSettings> settings, TimeProvider time) : IStudentPhotoService
{
    private static AccountImportException Error(AccountImportErrorKind kind, string code, string message) => new(kind, code, message);
    private async Task<StudentProfile> AuthorizeAsync(Guid id, bool write, CancellationToken ct)
    {
        if (write && actor.Role != "Staff") { throw Error(AccountImportErrorKind.Forbidden, "PHOTO_FORBIDDEN", "Only Staff can change student photos."); }
        var student = await repository.StudentAsync(id, ct);
        if (student is null || !actor.UserId.HasValue || actor.UniversityId != student.AppUser.UniversityId)
        { throw Error(AccountImportErrorKind.NotFound, "STUDENT_NOT_FOUND", "Student not found."); }
        if (actor.Role != "Staff" && !(actor.Role == "Student" && actor.UserId == id) &&
            !await repository.CanReadForExamAsync(id, actor.UserId.Value, actor.Role ?? "", ct))
        { throw Error(AccountImportErrorKind.NotFound, "STUDENT_NOT_FOUND", "Student not found."); }
        return student;
    }
    private async Task<StudentPhotoDto> ViewAsync(AccountImportPhoto photo, Guid revision, CancellationToken ct)
    {
        var expires = time.GetUtcNow().AddMinutes(5);
        return new(await storage.GetReadUrlAsync(photo.Bucket, photo.ObjectKey, expires, ct), expires, revision);
    }
    public async Task<StudentPhotoDto> GetAsync(Guid studentId, CancellationToken ct)
    {
        var student = await AuthorizeAsync(studentId, false, ct);
        var photo = student.Photo ?? throw Error(AccountImportErrorKind.NotFound, "PHOTO_NOT_FOUND", "Student photo not found.");
        return await ViewAsync(photo.Upload, photo.Revision, ct);
    }
    public async Task<StudentPhotoDto> SetAsync(Guid studentId, Guid? revision, string fileName, Stream file, CancellationToken ct)
    {
        await AuthorizeAsync(studentId, true, ct);
        var normalized = await AccountImportPhotoArchive.ImageAsync(fileName, file, ct);
        var upload = new AccountImportPhoto
        {
            UniversityId = actor.UniversityId!.Value, Bucket = settings.Value.BucketName,
            ObjectKey = $"{settings.Value.KeyPrefix.Trim('/')}/{actor.UniversityId}/{Guid.NewGuid():N}.{normalized.Extension}",
            ContentType = normalized.ContentType, SizeBytes = normalized.Content.LongLength,
            ContentSha256 = normalized.Sha256, ExpiresAt = time.GetUtcNow().AddHours(24)
        };
        // Persist before touching S3: an interrupted upload remains discoverable by cleanup.
        repository.AddUpload(upload);
        await repository.SaveAsync(ct);
        using (var data = new MemoryStream(normalized.Content, false))
        { await storage.UploadAsync(upload.Bucket, upload.ObjectKey, data, upload.ContentType, ct); }
        await using var transaction = await repository.BeginAsync(ct);
        repository.Clear();
        var student = await AuthorizeAsync(studentId, true, ct);
        upload = await repository.UploadAsync(upload.PhotoId, ct) ?? throw Error(AccountImportErrorKind.Conflict, "UPLOAD_EXPIRED", "Upload expired. Try again.");
        if (upload.Status != "Pending" || upload.ExpiresAt <= time.GetUtcNow() || !await storage.ExistsAsync(upload.Bucket, upload.ObjectKey, ct))
        { throw Error(AccountImportErrorKind.Conflict, "UPLOAD_EXPIRED", "Upload expired or is unavailable. Try again."); }
        if (student.Photo is { } current)
        {
            if (revision != current.Revision) { throw Error(AccountImportErrorKind.PreconditionFailed, "PHOTO_CHANGED", "Reload the photo and supply its current revision."); }
            current.Upload.Status = "DeletePending"; current.Upload.Revision = Guid.NewGuid();
            current.UploadId = upload.PhotoId; current.Upload = upload;
            current.Revision = Guid.NewGuid(); current.UploadedBy = actor.UserId!.Value; current.UpdatedAt = time.GetUtcNow();
        }
        else
        {
            if (revision.HasValue) { throw Error(AccountImportErrorKind.PreconditionFailed, "PHOTO_CHANGED", "The student photo changed. Reload and retry."); }
            student.Photo = new StudentPhoto { StudentId = studentId, UploadId = upload.PhotoId, Upload = upload,
                UploadedBy = actor.UserId!.Value, CreatedAt = time.GetUtcNow(), UpdatedAt = time.GetUtcNow() };
            repository.AddPhoto(student.Photo);
        }
        upload.Status = "Attached"; upload.Revision = Guid.NewGuid();
        repository.Audit(actor.UserId!.Value, actor.UniversityId!.Value, studentId, "SetStudentPhoto");
        await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return await ViewAsync(upload, student.Photo!.Revision, ct);
    }
    public async Task DeleteAsync(Guid studentId, Guid revision, CancellationToken ct)
    {
        await AuthorizeAsync(studentId, true, ct);
        await using var transaction = await repository.BeginAsync(ct);
        repository.Clear();
        var student = await AuthorizeAsync(studentId, true, ct);
        var photo = student.Photo ?? throw Error(AccountImportErrorKind.NotFound, "PHOTO_NOT_FOUND", "Student photo not found.");
        if (revision != photo.Revision) { throw Error(AccountImportErrorKind.PreconditionFailed, "PHOTO_CHANGED", "Reload the photo and supply its current revision."); }
        photo.Upload.Status = "DeletePending"; photo.Upload.Revision = Guid.NewGuid();
        repository.RemovePhoto(photo);
        repository.Audit(actor.UserId!.Value, actor.UniversityId!.Value, studentId, "DeleteStudentPhoto");
        await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
    }
}
