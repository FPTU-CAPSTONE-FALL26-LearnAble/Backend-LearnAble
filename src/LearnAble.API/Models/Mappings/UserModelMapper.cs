using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class UserModelMapper
{
    public static CreateUserRequest ToServiceDto(this CreateUserRequestModel model) =>
    new(model.FullName, model.DateOfBirth, model.Gender, model.Phone,
        model.Email, model.UserCode, model.Password, model.Role, model.UniversityId);

    public static UpdateUserRequest ToServiceDto(this UpdateUserRequestModel model) =>
        new(model.FullName, model.DateOfBirth, model.Gender, model.Phone);

    public static UserQueryParameters ToServiceDto(this UserQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            Role = model.Role,
            Status = model.Status,
            UniversityId = model.UniversityId,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static UserResponseModel ToResponseModel(this UserDto dto) =>
        new()
        {
            Revision = dto.Revision,
            UserId = dto.UserId,
            UniversityId = dto.UniversityId,
            UserCode = dto.UserCode,
            Email = dto.Email,
            FullName = dto.FullName,
            Phone = dto.Phone,
            DateOfBirth = dto.DateOfBirth,
            Gender = dto.Gender,
            Role = dto.Role.ToString(),
            Status = dto.Status.ToString(),
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<UserResponseModel> ToResponseModel(this PagedResult<UserDto> paged) =>
        new()
        {
            Items = paged.Items.Select(u => u.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
