using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class UserPhotoService(IUserPhotoRepository repository, IUniversityAccessContext actor,
    IUserPhotoStorage storage, IOptions<UserPhotoSettings> settings, TimeProvider time, IFaceEmbeddingEngine? faceEngine = null) : IUserPhotoService
{
    private static AccountImportException Error(AccountImportErrorKind kind, string code, string message) => new(kind, code, message);
    private async Task<AppUser> AuthorizeAsync(Guid id, bool write, bool studentOnly, CancellationToken ct)
    {
        if (write && actor.Role != "Staff") { throw Error(AccountImportErrorKind.Forbidden, "PHOTO_FORBIDDEN", "Only Staff can change user photos."); }
        var user = await repository.UserAsync(id, ct);
        if (user is null || !actor.UserId.HasValue || actor.UniversityId != user.UniversityId ||
            user.Role is not (UserRole.Student or UserRole.Staff or UserRole.Lecturer or UserRole.Examiner) ||
            studentOnly && user.Role != UserRole.Student || actor.Role is not ("Staff" or "Student" or "Lecturer" or "Examiner"))
        { throw Error(AccountImportErrorKind.NotFound, studentOnly ? "STUDENT_NOT_FOUND" : "USER_NOT_FOUND", "Photo owner not found."); }
        if (actor.Role != "Staff" && actor.UserId != id &&
            !(user.Role == UserRole.Student && await repository.CanReadForExamAsync(id, actor.UserId.Value, actor.Role ?? "", ct)))
        { throw Error(AccountImportErrorKind.NotFound, studentOnly ? "STUDENT_NOT_FOUND" : "USER_NOT_FOUND", "Photo owner not found."); }
        return user;
    }
    private async Task<UserPhotoDto> ViewAsync(AccountImportPhoto photo, Guid revision, CancellationToken ct, string? faceCheck = null)
    {
        var expires = time.GetUtcNow().AddMinutes(5);
        return new(await storage.GetReadUrlAsync(photo.Bucket, photo.ObjectKey, expires, ct), expires, revision, faceCheck);
    }
    public async Task<UserPhotoDto> GetAsync(Guid userId, CancellationToken ct, bool studentOnly = false)
    {
        var user = await AuthorizeAsync(userId, false, studentOnly, ct);
        var photo = user.Photo;
        if (photo?.Upload is null || photo.Upload.UniversityId != user.UniversityId || photo.Upload.Status != "Attached")
        { throw Error(AccountImportErrorKind.NotFound, "PHOTO_NOT_FOUND", "User photo not found."); }
        return await ViewAsync(photo.Upload, photo.Revision, ct, photo.FaceCheck);
    }
    public async Task<UserPhotoDto> SetAsync(Guid userId, Guid? revision, string fileName, Stream file, CancellationToken ct, bool studentOnly = false)
    {
        await AuthorizeAsync(userId, true, studentOnly, ct);
        var normalized = await AccountImportPhotoArchive.ImageAsync(fileName, file, ct);
        string? faceCheck = null;
        if (faceEngine?.Available == true)
        {
            try { faceCheck = await faceEngine.CheckPhotoAsync(normalized.Content, ct); }
            catch (FaceSignInException) { /* Detection availability must not block Staff's photo upload. */ }
        }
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
        var user = await AuthorizeAsync(userId, true, studentOnly, ct);
        upload = await repository.UploadAsync(upload.PhotoId, ct) ?? throw Error(AccountImportErrorKind.Conflict, "UPLOAD_EXPIRED", "Upload expired. Try again.");
        if (upload.Status != "Pending" || upload.ExpiresAt <= time.GetUtcNow() || !await storage.ExistsAsync(upload.Bucket, upload.ObjectKey, ct))
        { throw Error(AccountImportErrorKind.Conflict, "UPLOAD_EXPIRED", "Upload expired or is unavailable. Try again."); }
        if (user.Photo is { } current)
        {
            if (revision != current.Revision) { throw Error(AccountImportErrorKind.PreconditionFailed, "PHOTO_CHANGED", "Reload the photo and supply its current revision."); }
            current.Upload.Status = "DeletePending"; current.Upload.Revision = Guid.NewGuid();
            current.UploadId = upload.PhotoId; current.Upload = upload;
            current.Revision = Guid.NewGuid(); current.UploadedBy = actor.UserId!.Value; current.UpdatedAt = time.GetUtcNow();
        }
        else
        {
            if (revision.HasValue) { throw Error(AccountImportErrorKind.PreconditionFailed, "PHOTO_CHANGED", "The user photo changed. Reload and retry."); }
            user.Photo = new UserPhoto { UserId = userId, UploadId = upload.PhotoId, Upload = upload,
                UploadedBy = actor.UserId!.Value, CreatedAt = time.GetUtcNow(), UpdatedAt = time.GetUtcNow() };
            repository.AddPhoto(user.Photo);
        }
        upload.Status = "Attached"; upload.Revision = Guid.NewGuid();
        user.Photo!.FaceCheck = faceCheck;
        repository.Audit(actor.UserId!.Value, actor.UniversityId!.Value, userId, "SetUserPhoto");
        await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return await ViewAsync(upload, user.Photo!.Revision, ct, faceCheck);
    }
    public async Task DeleteAsync(Guid userId, Guid revision, CancellationToken ct, bool studentOnly = false)
    {
        await AuthorizeAsync(userId, true, studentOnly, ct);
        await using var transaction = await repository.BeginAsync(ct);
        repository.Clear();
        var user = await AuthorizeAsync(userId, true, studentOnly, ct);
        var photo = user.Photo ?? throw Error(AccountImportErrorKind.NotFound, "PHOTO_NOT_FOUND", "User photo not found.");
        if (revision != photo.Revision) { throw Error(AccountImportErrorKind.PreconditionFailed, "PHOTO_CHANGED", "Reload the photo and supply its current revision."); }
        photo.Upload.Status = "DeletePending"; photo.Upload.Revision = Guid.NewGuid();
        repository.RemovePhoto(photo);
        repository.Audit(actor.UserId!.Value, actor.UniversityId!.Value, userId, "DeleteUserPhoto");
        await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
    }
}
