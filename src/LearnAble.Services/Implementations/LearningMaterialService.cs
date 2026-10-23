using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Materials;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public partial class LearningMaterialService : ILearningMaterialService
{
    private readonly IGenericRepository<LearningMaterial> _materialRepository;

    private readonly LearnAbleDbContext _db;
    private readonly IMaterialObjectStorage _storage;
    private readonly S3MaterialSettings _settings;
    private readonly ILogger<LearningMaterialService> _logger;
    private readonly IMaterialAccessContext? _access;

    public LearningMaterialService(LearnAbleDbContext db, IMaterialObjectStorage storage,
        IOptions<S3MaterialSettings> settings, ILogger<LearningMaterialService> logger, IMaterialAccessContext? access = null)
    {
        _db = db; _storage = storage; _settings = settings.Value; _logger = logger; _access = access;
        _materialRepository = new GenericRepository<LearningMaterial>(db);
    }

    private IQueryable<LearningMaterial> Visible => _access is null || _access.CanManage
        ? _materialRepository.GetQueryable()
        : _materialRepository.GetQueryable().Where(m => m.Status == MaterialStatus.Published);

    private void RequireManager()
    {
        if (_access is not null && !_access.CanManage) throw new InvalidRequestException("Only lecturers and administrators can manage learning materials.");
    }

    public async Task<PagedResult<LearningMaterialDto>> GetAllAsync(LearningMaterialQueryParameters queryParameters)
    {
        var query = Visible;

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
        var material = await Visible.FirstOrDefaultAsync(m => m.MaterialId == id);
        return material is null ? null : MapToDto(material);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateLearningMaterialRequest request)
    {
        RequireManager();
        var material = await Visible.FirstOrDefaultAsync(m => m.MaterialId == id);
        if (material is null) return false;

        material.Title = request.Title;
        material.Description = request.Description;
        material.Revision = Guid.NewGuid();
        material.UpdatedAt = DateTimeOffset.UtcNow;

        _materialRepository.Update(material);
        await SaveMetadataAsync(material);
        return true;
    }

    public Task<bool> PublishAsync(Guid id) => SetStatusAsync(id, MaterialStatus.Published);

    public Task<bool> ArchiveAsync(Guid id) => SetStatusAsync(id, MaterialStatus.Archived);

    private async Task<bool> SetStatusAsync(Guid id, MaterialStatus status)
    {
        RequireManager();
        var material = await Visible.FirstOrDefaultAsync(m => m.MaterialId == id);
        if (material is null) return false;

        material.Status = status;
        material.Revision = Guid.NewGuid();
        material.UpdatedAt = DateTimeOffset.UtcNow;

        _materialRepository.Update(material);
        await SaveMetadataAsync(material);
        return true;
    }

    private async Task SaveMetadataAsync(LearningMaterial material)
    {
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            _db.Entry(material).State = EntityState.Detached;
            throw new MaterialConflictException("Document changed concurrently. Reload and retry.");
        }
    }

    private LearningMaterialDto MapToDto(LearningMaterial material) => new(
        material.MaterialId, material.TopicId, material.UploadedBy, material.UploaderRole,
        material.Title, material.Description, material.MaterialType, material.FileUrl,
        material.FileName, material.MimeType, material.FileSizeBytes, material.PageCount,
        material.OcrStatus, material.IsTtsReady, material.IndexingStatus, material.Status,
        material.UploadedAt, material.UpdatedAt, material.Bucket != null && material.ObjectKey != null,
        _access is null || _access.CanManage ? material.ProcessingError : null);
}
