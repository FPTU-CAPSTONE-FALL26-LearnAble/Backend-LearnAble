using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class DepartmentModelMapper
{
    public static CreateDepartmentRequest ToServiceDto(this CreateDepartmentRequestModel model) =>
        new(model.DepartmentCode, model.DepartmentName, model.Description, model.UniversityId);

    public static UpdateDepartmentRequest ToServiceDto(this UpdateDepartmentRequestModel model) =>
        new(model.DepartmentName, model.Description);

    public static DepartmentQueryParameters ToServiceDto(this DepartmentQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            UniversityId = model.UniversityId,
            IsActive = model.IsActive,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static DepartmentResponseModel ToResponseModel(this DepartmentDto dto) =>
        new()
        {
            DepartmentId = dto.DepartmentId,
            UniversityId = dto.UniversityId,
            DepartmentCode = dto.DepartmentCode,
            DepartmentName = dto.DepartmentName,
            Description = dto.Description,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<DepartmentResponseModel> ToResponseModel(this PagedResult<DepartmentDto> paged) =>
        new()
        {
            Items = paged.Items.Select(d => d.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
