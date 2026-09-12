using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class MajorModelMapper
{
    public static CreateMajorRequest ToServiceDto(this CreateMajorRequestModel model) =>
        new(model.DepartmentId, model.MajorCode, model.MajorName, model.Description);

    public static UpdateMajorRequest ToServiceDto(this UpdateMajorRequestModel model) =>
        new(model.MajorName, model.Description);

    public static MajorQueryParameters ToServiceDto(this MajorQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            DepartmentId = model.DepartmentId,
            IsActive = model.IsActive,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static MajorResponseModel ToResponseModel(this MajorDto dto) =>
        new()
        {
            MajorId = dto.MajorId,
            DepartmentId = dto.DepartmentId,
            MajorCode = dto.MajorCode,
            MajorName = dto.MajorName,
            Description = dto.Description,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<MajorResponseModel> ToResponseModel(this PagedResult<MajorDto> paged) =>
        new()
        {
            Items = paged.Items.Select(m => m.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
