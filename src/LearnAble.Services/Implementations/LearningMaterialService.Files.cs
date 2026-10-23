using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Materials;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;

public partial class LearningMaterialService
{
    public async Task<LearningMaterialDto> CreateAsync(CreateLearningMaterialRequest request, string fileName, Stream data, CancellationToken ct = default)
    {
        RequireManager();
        if (request.UploaderRole is not (UserRole.Lecturer or UserRole.Admin))
            throw new InvalidRequestException("Uploader must be a lecturer or administrator.");
        var topic = await _db.Topics.Where(t => t.TopicId == request.TopicId)
            .Select(t => new { t.Subject.UniversityId }).SingleOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException("Topic", request.TopicId);
        var upload = await DocumentUpload.ReadAsync(fileName, data, ct);
        var material = new LearningMaterial
        {
            UniversityId = topic.UniversityId, TopicId = request.TopicId,
            UploadedBy = request.UploadedBy, UploaderRole = request.UploaderRole,
            Title = request.Title, Description = request.Description
        };
        await CheckDuplicateAsync(material, upload, ct);
        await StoreAsync(material, upload, true, ct);
        return MapToDto(material);
    }

    public async Task<MaterialFileResult> ReplaceFileAsync(Guid id, string fileName, Stream data, CancellationToken ct = default)
    {
        RequireManager();
        var material = await Visible.FirstOrDefaultAsync(m => m.MaterialId == id, ct)
            ?? throw new EntityNotFoundException("Learning material", id);
        var upload = await DocumentUpload.ReadAsync(fileName, data, ct);
        await CheckDuplicateAsync(material, upload, ct);
        var created = material.ObjectKey is null || material.Bucket is null;
        if (material.FileSha256 == upload.FileHash && material.FileName == upload.FileName
            && material.Bucket == _settings.BucketName && material.ObjectKey is not null
            && await _storage.ExistsAsync(material.Bucket, material.ObjectKey, ct))
            return new(MapToDto(material), false);
        await StoreAsync(material, upload, false, ct);
        return new(MapToDto(material), created);
    }

    private async Task CheckDuplicateAsync(LearningMaterial material, DocumentUpload upload, CancellationToken ct)
    {
        var duplicate = await _db.LearningMaterials.AsNoTracking().Where(m => m.UniversityId == material.UniversityId
                && m.MaterialId != material.MaterialId
                && (m.FileSha256 == upload.FileHash || (upload.TextHash != null && m.TextSha256 == upload.TextHash)))
            .Select(m => (Guid?)m.MaterialId).FirstOrDefaultAsync(ct);
        if (duplicate.HasValue)
            throw new MaterialConflictException($"Duplicate document in this university. Existing material: {duplicate.Value}.");
    }

    private async Task StoreAsync(LearningMaterial material, DocumentUpload upload, bool isNew, CancellationToken ct)
    {
        var oldBucket = material.Bucket;
        var oldKey = material.ObjectKey;
        var bucket = _settings.BucketName;
        var key = $"{_settings.KeyPrefix.Trim('/')}/{material.UniversityId}/{material.MaterialId}/{Guid.NewGuid():N}{upload.Extension}";
        await using var stream = new MemoryStream(upload.Bytes, false);
        await _storage.UploadAsync(bucket, key, stream, upload.MimeType, ct);
        try
        {
            material.Bucket = bucket; material.ObjectKey = key;
            material.FileSha256 = upload.FileHash; material.TextSha256 = upload.TextHash;
            material.FileUrl = ""; material.FileName = upload.FileName; material.MimeType = upload.MimeType;
            material.FileSizeBytes = upload.Bytes.LongLength; material.PageCount = upload.PageCount;
            material.MaterialType = upload.Type; material.Revision = Guid.NewGuid();
            material.OcrText = null; material.OcrStatus = OcrStatus.Pending;
            material.IndexingStatus = IndexingStatus.Pending; material.ProcessingError = null; material.IsTtsReady = false;
            // Replacing content requires publishing the new version explicitly.
            if (material.Status == MaterialStatus.Published) material.Status = MaterialStatus.Draft;
            material.UpdatedAt = DateTimeOffset.UtcNow;
            if (isNew) _db.LearningMaterials.Add(material);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            await CleanupAsync(bucket, key);
            // Don't leave a failed replacement available in this unit of work.
            _db.Entry(material).State = EntityState.Detached;
            if (ex is DbUpdateException)
                throw new MaterialConflictException("Document changed concurrently, duplicates another document, or its uploader/topic is no longer valid. Reload and retry.");
            throw;
        }
        if (oldBucket is not null && oldKey is not null) await CleanupAsync(oldBucket, oldKey);
    }

    public async Task<MaterialFileLink> GetFileAsync(Guid id, CancellationToken ct = default)
    {
        var material = await Visible.AsNoTracking().FirstOrDefaultAsync(m => m.MaterialId == id, ct)
            ?? throw new EntityNotFoundException("Learning material", id);
        if (material.Bucket is null || material.ObjectKey is null)
            throw new MaterialConflictException("This legacy material has no managed S3 file. A lecturer or administrator must re-upload it.");
        if (!await _storage.ExistsAsync(material.Bucket, material.ObjectKey, ct))
            throw new EntityNotFoundException("Material file", id);
        var expiry = DateTimeOffset.UtcNow.AddMinutes(10);
        return new(await _storage.GetReadUrlAsync(material.Bucket, material.ObjectKey, expiry, ct), expiry);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        RequireManager();
        var material = await Visible.FirstOrDefaultAsync(m => m.MaterialId == id, ct);
        if (material is null) return false;
        // Missing S3 objects are success; other storage failures retain the database row.
        if (material.Bucket is not null && material.ObjectKey is not null)
            await _storage.DeleteAsync(material.Bucket, material.ObjectKey, ct);
        _db.LearningMaterials.Remove(material);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            _db.Entry(material).State = EntityState.Detached;
            throw new MaterialConflictException("Document changed concurrently. Reload and retry deletion.");
        }
        return true;
    }

    private async Task CleanupAsync(string bucket, string key)
    {
        try { await _storage.DeleteAsync(bucket, key, CancellationToken.None); }
        catch (Exception)
        {
            // Keep the object key in server logs for an operator to retry cleanup; no signed URLs/credentials.
            _logger.LogWarning("Unable to clean up material object {Bucket}/{ObjectKey}.", bucket, key);
        }
    }
}
