using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class LearningMaterialModelMapper
{
    // UploadedBy/UploaderRole come from the caller's JWT, never from the request body:
    // the composite FK requires uploader_role to match the user's real role.
    public static CreateLearningMaterialRequest ToServiceDto(this CreateLearningMaterialRequestModel model, Guid uploadedBy, UserRole uploaderRole) =>
        new(model.TopicId, model.Title, model.Description, model.MaterialType, model.FileUrl,
            model.FileName, model.MimeType, model.FileSizeBytes, model.PageCount, uploadedBy, uploaderRole);

    public static UpdateLearningMaterialRequest ToServiceDto(this UpdateLearningMaterialRequestModel model) =>
        new(model.Title, model.Description, model.MaterialType, model.FileUrl,
            model.FileName, model.MimeType, model.FileSizeBytes, model.PageCount);

    public static LearningMaterialQueryParameters ToServiceDto(this LearningMaterialQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            TopicId = model.TopicId,
            UploadedBy = model.UploadedBy,
            MaterialType = model.MaterialType,
            Status = model.Status,
            OcrStatus = model.OcrStatus,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static LearningMaterialResponseModel ToResponseModel(this LearningMaterialDto dto) =>
        new()
        {
            MaterialId = dto.MaterialId,
            TopicId = dto.TopicId,
            UploadedBy = dto.UploadedBy,
            UploaderRole = dto.UploaderRole.ToString(),
            Title = dto.Title,
            Description = dto.Description,
            MaterialType = dto.MaterialType.ToString(),
            FileUrl = dto.FileUrl,
            FileName = dto.FileName,
            MimeType = dto.MimeType,
            FileSizeBytes = dto.FileSizeBytes,
            PageCount = dto.PageCount,
            OcrStatus = dto.OcrStatus.ToString(),
            IsTtsReady = dto.IsTtsReady,
            IsIndexed = dto.IsIndexed,
            Status = dto.Status.ToString(),
            UploadedAt = dto.UploadedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<LearningMaterialResponseModel> ToResponseModel(this PagedResult<LearningMaterialDto> paged) =>
        new()
        {
            Items = paged.Items.Select(lm => lm.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
