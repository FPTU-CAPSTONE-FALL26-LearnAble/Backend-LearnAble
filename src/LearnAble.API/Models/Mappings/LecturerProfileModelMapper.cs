using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class LecturerProfileModelMapper
{
    public static CreateLecturerProfileRequest ToServiceDto(this CreateLecturerProfileRequestModel model) =>
        new(model.UserId, model.DepartmentId, model.AcademicRank, model.OfficeRoom, model.HireDate, model.Bio);

    public static UpdateLecturerProfileRequest ToServiceDto(this UpdateLecturerProfileRequestModel model) =>
        new(model.DepartmentId, model.AcademicRank, model.OfficeRoom, model.HireDate, model.Bio);

    public static LecturerProfileQueryParameters ToServiceDto(this LecturerProfileQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            UserId = model.UserId,
            DepartmentId = model.DepartmentId,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static LecturerProfileResponseModel ToResponseModel(this LecturerProfileDto dto) =>
        new()
        {
            LecturerProfileId = dto.LecturerProfileId,
            UserId = dto.UserId,
            UserRole = dto.UserRole.ToString(),
            DepartmentId = dto.DepartmentId,
            AcademicRank = dto.AcademicRank,
            OfficeRoom = dto.OfficeRoom,
            HireDate = dto.HireDate,
            Bio = dto.Bio,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<LecturerProfileResponseModel> ToResponseModel(this PagedResult<LecturerProfileDto> paged) =>
        new()
        {
            Items = paged.Items.Select(lp => lp.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
