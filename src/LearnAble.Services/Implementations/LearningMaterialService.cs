using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class LearningMaterialService : ILearningMaterialService
{
    private readonly IGenericRepository<LearningMaterial> _materialRepository;
    private readonly IGenericRepository<Topic> _topicRepository;

    public LearningMaterialService(
        IGenericRepository<LearningMaterial> materialRepository,
        IGenericRepository<Topic> topicRepository)
    {
        _materialRepository = materialRepository;
        _topicRepository = topicRepository;
    }

    public async Task<PagedResult<LearningMaterialDto>> GetAllAsync(LearningMaterialQueryParameters queryParameters)
    {
        var query = _materialRepository.GetQueryable();

        // ---- Search: Title ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(lm => lm.Title.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.TopicId.HasValue)
        {
            query = query.Where(lm => lm.TopicId == queryParameters.TopicId.Value);
        }
        if (queryParameters.UploadedBy.HasValue)
        {
            query = query.Where(lm => lm.UploadedBy == queryParameters.UploadedBy.Value);
        }
        if (queryParameters.MaterialType.HasValue)
        {
            query = query.Where(lm => lm.MaterialType == queryParameters.MaterialType.Value);
        }
        if (queryParameters.Status.HasValue)
        {
            query = query.Where(lm => lm.Status == queryParameters.Status.Value);
        }
        if (queryParameters.OcrStatus.HasValue)
        {
            query = query.Where(lm => lm.OcrStatus == queryParameters.OcrStatus.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "-UploadedAt" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "title" => isDescending
                ? query.OrderByDescending(lm => lm.Title)
                : query.OrderBy(lm => lm.Title),
            "filesizebytes" => isDescending
                ? query.OrderByDescending(lm => lm.FileSizeBytes)
                : query.OrderBy(lm => lm.FileSizeBytes),
            _ => isDescending
                ? query.OrderByDescending(lm => lm.UploadedAt)
                : query.OrderBy(lm => lm.UploadedAt)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<LearningMaterialDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<LearningMaterialDto?> GetByIdAsync(Guid id)
    {
        var material = await _materialRepository.GetByIdAsync(id);
        return material is null ? null : MapToDto(material);
    }

    public async Task<LearningMaterialDto> CreateAsync(CreateLearningMaterialRequest request)
    {
        var topic = await _topicRepository.GetByIdAsync(request.TopicId);
        if (topic is null)
            throw new EntityNotFoundException("Topic", request.TopicId);

        var material = new LearningMaterial
        {
            TopicId = request.TopicId,
            UploadedBy = request.UploadedBy,
            UploaderRole = request.UploaderRole,
            Title = request.Title,
            Description = request.Description,
            MaterialType = request.MaterialType,
            FileUrl = request.FileUrl,
            FileName = request.FileName,
            MimeType = request.MimeType,
            FileSizeBytes = request.FileSizeBytes,
            PageCount = request.PageCount,
            // OCR, TTS and indexing are produced by the background pipeline, never by the caller.
            OcrStatus = OcrStatus.Pending,
            IsTtsReady = false,
            IsIndexed = false,
            Status = MaterialStatus.Draft
        };

        await _materialRepository.AddAsync(material);
        try
        {
            await _materialRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // The composite FK (uploaded_by, uploader_role) -> app_user(user_id, role) no longer
            // resolves: the token still names a lecturer whose role changed, or who was removed.
            throw new InvalidRequestException(
                $"User '{request.UploadedBy}' is no longer a valid '{request.UploaderRole}'. Sign in again to refresh the access token.");
        }

        return MapToDto(material);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateLearningMaterialRequest request)
    {
        var material = await _materialRepository.GetByIdAsync(id);
        if (material is null) return false;

        material.Title = request.Title;
        material.Description = request.Description;
        material.MaterialType = request.MaterialType;
        material.FileUrl = request.FileUrl;
        material.FileName = request.FileName;
        material.MimeType = request.MimeType;
        material.FileSizeBytes = request.FileSizeBytes;
        material.PageCount = request.PageCount;
        material.UpdatedAt = DateTimeOffset.UtcNow;

        _materialRepository.Update(material);
        await _materialRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> PublishAsync(Guid id) => SetStatusAsync(id, MaterialStatus.Published);

    public Task<bool> ArchiveAsync(Guid id) => SetStatusAsync(id, MaterialStatus.Archived);

    private async Task<bool> SetStatusAsync(Guid id, MaterialStatus status)
    {
        var material = await _materialRepository.GetByIdAsync(id);
        if (material is null) return false;

        material.Status = status;
        material.UpdatedAt = DateTimeOffset.UtcNow;

        _materialRepository.Update(material);
        await _materialRepository.SaveChangesAsync();
        return true;
    }

    private static LearningMaterialDto MapToDto(LearningMaterial material) => new(
        material.MaterialId, material.TopicId, material.UploadedBy, material.UploaderRole,
        material.Title, material.Description, material.MaterialType, material.FileUrl,
        material.FileName, material.MimeType, material.FileSizeBytes, material.PageCount,
        material.OcrStatus, material.IsTtsReady, material.IsIndexed, material.Status,
        material.UploadedAt, material.UpdatedAt);
}
