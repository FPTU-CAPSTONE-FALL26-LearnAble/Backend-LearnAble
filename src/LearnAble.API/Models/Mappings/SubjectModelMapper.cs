using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class SubjectModelMapper
{
    public static CreateSubjectRequest ToServiceDto(this CreateSubjectRequestModel model) =>
        new(model.DepartmentId, model.SubjectCode, model.SubjectNameEn, model.SubjectNameVi, model.Description, model.UniversityId);

    public static UpdateSubjectRequest ToServiceDto(this UpdateSubjectRequestModel model) =>
        new(model.SubjectNameEn, model.SubjectNameVi, model.Description);

    public static SubjectQueryParameters ToServiceDto(this SubjectQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            DepartmentId = model.DepartmentId,
            UniversityId = model.UniversityId,
            IsActive = model.IsActive,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static SubjectResponseModel ToResponseModel(this SubjectDto dto) =>
        new()
        {
            SubjectId = dto.SubjectId,
            UniversityId = dto.UniversityId,
            DepartmentId = dto.DepartmentId,
            SubjectCode = dto.SubjectCode,
            SubjectNameEn = dto.SubjectNameEn,
            SubjectNameVi = dto.SubjectNameVi,
            Description = dto.Description,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<SubjectResponseModel> ToResponseModel(this PagedResult<SubjectDto> paged) =>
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
