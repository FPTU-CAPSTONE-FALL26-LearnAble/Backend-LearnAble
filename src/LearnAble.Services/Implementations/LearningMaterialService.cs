using LearnAble.BE.Services.Settings;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.Materials;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Repositories.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public partial class LearningMaterialService : ILearningMaterialService
{
    private readonly ILearningMaterialRepository _materialRepository;
    private readonly IMaterialObjectStorage _storage;
    private readonly S3MaterialSettings _settings;
    private readonly ILogger<LearningMaterialService> _logger;
    private readonly IMaterialAccessContext _access;
    private readonly ILearningMaterialIndexService _indexer;
    private readonly IPdfPageOcr? _ocr;
    private readonly IImageOcr? _imageOcr;
    public LearningMaterialService(
        ILearningMaterialRepository materialRepository,
        IMaterialObjectStorage storage,
        IOptions<S3MaterialSettings> settings,
        ILogger<LearningMaterialService> logger,
        IMaterialAccessContext access,
        ILearningMaterialIndexService indexer,
        IPdfPageOcr? ocr = null,
        IImageOcr? imageOcr = null
    )
    {
        _materialRepository = materialRepository;
        _storage = storage;
        _settings = settings.Value;
        _logger = logger;
        _access = access;
        _indexer = indexer;
        _ocr = ocr;
        _imageOcr = imageOcr;
    }

    private void RequireManager()
    {
        if (!_access.CanManage)
        {
            throw new InvalidRequestException("Only lecturers and administrators can manage learning materials.");
        }
    }

    public async Task<PagedResult<LearningMaterialDto>> GetAllAsync(LearningMaterialQueryParameters queryParameters)
    {
        var filter = new LearningMaterialFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            TopicId = queryParameters.TopicId,
            UploadedBy = queryParameters.UploadedBy,
            MaterialType = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.MaterialType),
            Status = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Status),
            OcrStatus = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.OcrStatus),
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _materialRepository.GetPageAsync(filter, _access.CanManage);
        return new PagedResult<LearningMaterialDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<LearningMaterialDto?> GetByIdAsync(Guid id)
    {
        var material = await _materialRepository.GetVisibleAsync(id, _access.CanManage);
        return material is null ? null : MapToDto(material);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateLearningMaterialRequest request)
    {
        RequireManager();
        var material = await _materialRepository.GetVisibleAsync(id, _access.CanManage);
        if (material is null)
        {
            return false;
        }

        material.Title = request.Title;
        material.Description = request.Description;
        material.Revision = Guid.NewGuid();
        material.IndexingStatus = IndexingStatus.Pending;
        material.UpdatedAt = DateTimeOffset.UtcNow;
        _materialRepository.Update(material);
        await SaveMetadataAsync(material);
        if (material.Status == MaterialStatus.Published && material.MaterialType is (MaterialType.PDF or MaterialType.PPTX))
        {
            await TryIndexDocumentAsync(material, CancellationToken.None);
        }
        return true;
    }

    public Task<bool> PublishAsync(Guid id)
    {
        return SetStatusAsync(id, MaterialStatus.Published);
    }

    public Task<bool> ArchiveAsync(Guid id)
    {
        return SetStatusAsync(id, MaterialStatus.Archived);
    }

    private async Task<bool> SetStatusAsync(Guid id, MaterialStatus status)
    {
        RequireManager();
        var material = await _materialRepository.GetVisibleAsync(id, _access.CanManage);
        if (material is null)
        {
            return false;
        }

        material.Status = status;
        material.Revision = Guid.NewGuid();
        material.IndexingStatus = IndexingStatus.Pending;
        material.UpdatedAt = DateTimeOffset.UtcNow;
        _materialRepository.Update(material);
        await SaveMetadataAsync(material);
        if (status == MaterialStatus.Published && material.MaterialType is (MaterialType.PDF or MaterialType.PPTX))
        {
            await TryIndexDocumentAsync(material, CancellationToken.None);
        }
        return true;
    }

    private async Task SaveMetadataAsync(LearningMaterial material)
    {
        try
        {
            await _materialRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.Concurrency)
        {
            _materialRepository.Detach(material);
            throw new MaterialConflictException("Document changed concurrently. Reload and retry.");
        }
    }

    private LearningMaterialDto MapToDto(LearningMaterial material)
    {
        return new(
            material.MaterialId,
            material.TopicId,
            material.UploadedBy,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(material.UploaderRole),
            material.Title,
            material.Description,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(material.MaterialType),
            material.FileUrl,
            material.FileName,
            material.MimeType,
            material.FileSizeBytes,
            material.PageCount,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(material.OcrStatus),
            material.IsTtsReady,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(material.IndexingStatus),
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(material.Status),
            material.UploadedAt,
            material.UpdatedAt,
            material.Bucket != null && material.ObjectKey != null,
            _access.CanManage ? material.ProcessingError : null
        );
    }
}
