using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Materials;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;
public partial class LearningMaterialService
{
    public async Task<LearningMaterialDto> CreateAsync(CreateLearningMaterialRequest request, string fileName, Stream data, CancellationToken ct = default)
    {
        RequireManager();
        if (request.UploaderRole != LearnAble.BE.Services.Enums.UserRole.Lecturer)
        {
            throw new InvalidRequestException("Uploader must be a lecturer or administrator.");
        }

        var universityId = await _materialRepository.GetTopicUniversityAsync(request.TopicId, ct) ?? throw new EntityNotFoundException("Topic", request.TopicId);
        var upload = await DocumentUpload.ReadAsync(fileName, data, ct, _ocr, _imageOcr);
        var material = new LearningMaterial
        {
            UniversityId = universityId,
            TopicId = request.TopicId,
            UploadedBy = request.UploadedBy,
            UploaderRole = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.UploaderRole),
            Title = request.Title,
            Description = request.Description
        };
        await CheckDuplicateAsync(material, upload, ct);
        await StoreAsync(material, upload, true, ct);
        await TryIndexDocumentAsync(material, ct);
        return MapToDto(material);
    }

    public async Task<MaterialFileResult> ReplaceFileAsync(Guid id, string fileName, Stream data, CancellationToken ct = default)
    {
        RequireManager();
        var material = await _materialRepository.GetVisibleAsync(id, _access.CanManage, ct) ?? throw new EntityNotFoundException("Learning material", id);
        var upload = await DocumentUpload.ReadAsync(fileName, data, ct, _ocr, _imageOcr);
        await CheckDuplicateAsync(material, upload, ct);
        var created = material.ObjectKey is null || material.Bucket is null;
        if (material.FileSha256 == upload.FileHash && material.FileName == upload.FileName && material.Bucket == _settings.BucketName && material.ObjectKey is not null && await _storage.ExistsAsync(material.Bucket, material.ObjectKey, ct))
        {
            material.PageCount = upload.PageCount;
            if (upload.Type == MaterialType.PPTX && upload.UsedOcr && material.OcrStatus != OcrStatus.Done)
            {
                await _materialRepository.RefreshExtractedPagesAsync(material, upload.Pages, ct);
                material.OcrStatus = OcrStatus.Done;
                material.Revision = Guid.NewGuid();
                material.IndexingStatus = IndexingStatus.Pending;
            }
            else { await _materialRepository.AddPagesAsync(material, upload.Pages, ct); }
            await _materialRepository.SaveChangesAsync(ct);
            await TryIndexDocumentAsync(material, ct);
            return new(MapToDto(material), false);
        }

        await StoreAsync(material, upload, false, ct);
        await TryIndexDocumentAsync(material, ct);
        return new(MapToDto(material), created);
    }

    private async Task TryIndexDocumentAsync(LearningMaterial material, CancellationToken ct)
    {
        if (material.MaterialType is not (MaterialType.PDF or MaterialType.PPTX)) { return; }
        try
        {
            await _indexer.IndexAsync(material.MaterialId, ct);
        }
        catch (Exception ex) when (ex is LearningAssistantException or InvalidRequestException or MaterialConflictException or FileStorageException)
        {
            // Upload is durable even if indexing fails. The material DTO exposes indexing status/error to managers.
            _logger.LogWarning("Document {MaterialId} was saved but indexing did not complete ({ErrorType}).", material.MaterialId, ex.GetType().Name);
        }
    }

    private async Task CheckDuplicateAsync(LearningMaterial material, DocumentUpload upload, CancellationToken ct)
    {
        var duplicate = await _materialRepository.FindDuplicateAsync(material.UniversityId, material.MaterialId, upload.FileHash, upload.TextHash, ct);
        if (duplicate.HasValue)
        {
            throw new MaterialConflictException($"Duplicate document in this university. Existing material: {duplicate.Value}.");
        }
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
            material.Bucket = bucket;
            material.ObjectKey = key;
            material.FileSha256 = upload.FileHash;
            material.TextSha256 = upload.TextHash;
            material.FileUrl = "";
            material.FileName = upload.FileName;
            material.MimeType = upload.MimeType;
            material.FileSizeBytes = upload.Bytes.LongLength;
            material.PageCount = upload.PageCount;
            material.MaterialType = upload.Type;
            material.Revision = Guid.NewGuid();
            material.OcrText = null;
            material.OcrStatus = upload.UsedOcr ? OcrStatus.Done : upload.Type == MaterialType.PDF && upload.Pages.Any(string.IsNullOrWhiteSpace) ? OcrStatus.Pending : OcrStatus.NotRequired;
            material.IndexingStatus = IndexingStatus.Pending;
            material.ProcessingError = null;
            material.IsTtsReady = false;
            // Replacing content requires publishing the new version explicitly.
            if (material.Status == MaterialStatus.Published)
            {
                material.Status = MaterialStatus.Draft;
            }

            material.UpdatedAt = DateTimeOffset.UtcNow;
            if (isNew)
            {
                await _materialRepository.AddAsync(material);
            }

            await _materialRepository.AddPagesAsync(material, upload.Pages, ct);
            await _materialRepository.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            await CleanupAsync(bucket, key);
            // Don't leave a failed replacement available in this unit of work.
            _materialRepository.Detach(material);
            if (ex is RepositoryException)
            {
                throw new MaterialConflictException("Document changed concurrently, duplicates another document, or its uploader/topic is no longer valid. Reload and retry.");
            }

            throw;
        }

        if (oldBucket is not null && oldKey is not null)
        {
            await CleanupAsync(oldBucket, oldKey);
        }
    }

    public async Task<MaterialFileLink> GetFileAsync(Guid id, CancellationToken ct = default)
    {
        var material = await _materialRepository.GetVisibleAsync(id, _access.CanManage, ct) ?? throw new EntityNotFoundException("Learning material", id);
        if (material.Bucket is null || material.ObjectKey is null)
        {
            throw new MaterialConflictException("This legacy material has no managed S3 file. A lecturer or administrator must re-upload it.");
        }

        if (!await _storage.ExistsAsync(material.Bucket, material.ObjectKey, ct))
        {
            throw new EntityNotFoundException("Material file", id);
        }

        var expiry = DateTimeOffset.UtcNow.AddMinutes(10);
        return new(await _storage.GetReadUrlAsync(material.Bucket, material.ObjectKey, expiry, ct), expiry);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        RequireManager();
        var material = await _materialRepository.GetVisibleAsync(id, _access.CanManage, ct);
        if (material is null)
        {
            return false;
        }

        // Missing S3 objects are success; other storage failures retain the database row.
        if (material.Bucket is not null && material.ObjectKey is not null)
        {
            await _storage.DeleteAsync(material.Bucket, material.ObjectKey, ct);
        }

        _materialRepository.Remove(material);
        try
        {
            await _materialRepository.SaveChangesAsync(ct);
        }
        catch (RepositoryException)
        {
            _materialRepository.Detach(material);
            throw new MaterialConflictException("Document changed concurrently. Reload and retry deletion.");
        }

        return true;
    }

    private async Task CleanupAsync(string bucket, string key)
    {
        try
        {
            await _storage.DeleteAsync(bucket, key, CancellationToken.None);
        }
        catch (Exception)
        {
            // Keep the object key in server logs for an operator to retry cleanup; no signed URLs/credentials.
            _logger.LogWarning("Unable to clean up material object {Bucket}/{ObjectKey}.", bucket, key);
        }
    }
}
