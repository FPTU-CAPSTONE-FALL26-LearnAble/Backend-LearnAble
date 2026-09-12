using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class SpecializationModelMapper
{
    public static CreateSpecializationRequest ToServiceDto(this CreateSpecializationRequestModel model) =>
        new(model.MajorId, model.SpecializationCode, model.SpecializationName, model.Description);

    public static UpdateSpecializationRequest ToServiceDto(this UpdateSpecializationRequestModel model) =>
        new(model.SpecializationName, model.Description);

    public static SpecializationQueryParameters ToServiceDto(this SpecializationQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            MajorId = model.MajorId,
            IsActive = model.IsActive,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static SpecializationResponseModel ToResponseModel(this SpecializationDto dto) =>
        new()
        {
            SpecializationId = dto.SpecializationId,
            MajorId = dto.MajorId,
            SpecializationCode = dto.SpecializationCode,
            SpecializationName = dto.SpecializationName,
            Description = dto.Description,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<SpecializationResponseModel> ToResponseModel(this PagedResult<SpecializationDto> paged) =>
        new()
        {
            Items = paged.Items.Select(s => s.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
