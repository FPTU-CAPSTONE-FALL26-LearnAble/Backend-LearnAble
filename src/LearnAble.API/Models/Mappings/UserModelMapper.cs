using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class UserModelMapper
{
    public static CreateUserRequest ToServiceDto(this CreateUserRequestModel model) =>
    new(model.FullName, model.Dob, model.Gender, model.PhoneNumber, model.Address,
        model.Email,model.UserCode, model.UserName, model.Password, model.Role);

    public static UpdateUserRequest ToServiceDto(this UpdateUserRequestModel model) =>
        new(model.FullName, model.Dob, model.Gender, model.PhoneNumber, model.Address);

    public static UserQueryParameters ToServiceDto(this UserQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            Role = model.Role,
            Status = model.Status,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static UserResponseModel ToResponseModel(this UserDto dto) =>
        new()
        {
            UserId = dto.UserId,
            FullName = dto.FullName,
            Dob = dto.Dob,
            Gender = dto.Gender,
            PhoneNumber = dto.PhoneNumber,
            Address = dto.Address,
            UserName = dto.UserName,
            UserCode = dto.UserCode,
            Email = dto.Email,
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
