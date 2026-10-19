using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class SemesterModelMapper
{
    public static CreateSemesterRequest ToServiceDto(this CreateSemesterRequestModel model) =>
        new(model.SemesterCode, model.SemesterName, model.AcademicYear, model.StartDate, model.EndDate, model.UniversityId);

    public static UpdateSemesterRequest ToServiceDto(this UpdateSemesterRequestModel model) =>
        new(model.SemesterName, model.AcademicYear, model.StartDate, model.EndDate);

    public static SemesterQueryParameters ToServiceDto(this SemesterQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            Status = model.Status,
            AcademicYear = model.AcademicYear,
            UniversityId = model.UniversityId,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static SemesterResponseModel ToResponseModel(this SemesterDto dto) =>
        new()
        {
            SemesterId = dto.SemesterId,
            UniversityId = dto.UniversityId,
            SemesterCode = dto.SemesterCode,
            SemesterName = dto.SemesterName,
            AcademicYear = dto.AcademicYear,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Status = dto.Status.ToString(),
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<SemesterResponseModel> ToResponseModel(this PagedResult<SemesterDto> paged) =>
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
