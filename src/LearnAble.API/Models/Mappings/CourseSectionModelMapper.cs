using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class CourseSectionModelMapper
{
    public static CreateCourseSectionRequest ToServiceDto(this CreateCourseSectionRequestModel model) =>
        new(model.SubjectId, model.SemesterId, model.LecturerId, model.SectionCode, model.Capacity);

    public static UpdateCourseSectionRequest ToServiceDto(this UpdateCourseSectionRequestModel model) =>
        new(model.LecturerId, model.Capacity);

    public static CourseSectionQueryParameters ToServiceDto(this CourseSectionQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            SubjectId = model.SubjectId,
            SemesterId = model.SemesterId,
            LecturerId = model.LecturerId,
            Status = model.Status,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static CourseSectionResponseModel ToResponseModel(this CourseSectionDto dto) =>
        new()
        {
            SectionId = dto.SectionId,
            SubjectId = dto.SubjectId,
            SemesterId = dto.SemesterId,
            LecturerId = dto.LecturerId,
            LecturerRole = dto.LecturerRole.ToString(),
            SectionCode = dto.SectionCode,
            Capacity = dto.Capacity,
            Status = dto.Status.ToString(),
            CreatedAt = dto.CreatedAt
        };

    public static PagedResponseModel<CourseSectionResponseModel> ToResponseModel(this PagedResult<CourseSectionDto> paged) =>
        new()
        {
            Items = paged.Items.Select(cs => cs.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
