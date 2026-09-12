using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class SyllabusModelMapper
{
    // CreatedBy/AuthorRole come from the caller's JWT, never from the request body:
    // the composite FK requires author_role to match the user's real role.
    public static CreateSyllabusRequest ToServiceDto(this CreateSyllabusRequestModel model, Guid createdBy, UserRole authorRole) =>
        new(model.SubjectId, model.SyllabusCode, model.SyllabusName, model.Version, createdBy, authorRole);

    public static UpdateSyllabusRequest ToServiceDto(this UpdateSyllabusRequestModel model) =>
        new(model.SyllabusName, model.Version);

    public static SyllabusQueryParameters ToServiceDto(this SyllabusQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            SubjectId = model.SubjectId,
            CreatedBy = model.CreatedBy,
            IsActive = model.IsActive,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static SyllabusResponseModel ToResponseModel(this SyllabusDto dto) =>
        new()
        {
            SyllabusId = dto.SyllabusId,
            SubjectId = dto.SubjectId,
            CreatedBy = dto.CreatedBy,
            AuthorRole = dto.AuthorRole.ToString(),
            SyllabusCode = dto.SyllabusCode,
            SyllabusName = dto.SyllabusName,
            Version = dto.Version,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<SyllabusResponseModel> ToResponseModel(this PagedResult<SyllabusDto> paged) =>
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
