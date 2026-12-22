using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class AuthModelMapper
{
    public static CurrentUserResponseModel ToResponseModel(this CurrentUserDto dto) => new()
    {
        UserId = dto.UserId, UniversityId = dto.UniversityId, UserCode = dto.UserCode, FullName = dto.FullName,
        Email = dto.Email, Role = dto.Role, MustChangePassword = dto.MustChangePassword, Status = dto.Status,
        Phone = dto.Phone, DateOfBirth = dto.DateOfBirth, Gender = dto.Gender, GoogleLinked = dto.GoogleLinked,
        University = dto.University is null ? null : new(dto.University.UniversityId, dto.University.Code, dto.University.Name, dto.University.ShortName, dto.University.LogoUrl),
        Photo = dto.Photo is null ? null : new(dto.Photo.Url, dto.Photo.ExpiresAt, dto.Photo.Revision, dto.Photo.FaceCheck)
    };

    public static LoginRequest ToServiceDto(this LoginRequestModel model) =>
    new(model.Identifier, model.Password);

    public static RefreshTokenRequest ToServiceDto(this RefreshTokenRequestModel model) =>
        new(model.RefreshToken);

    public static LogoutRequest ToServiceDto(this LogoutRequestModel model) =>
        new(model.RefreshToken);

    public static AuthResponseModel ToResponseModel(this AuthResultDto dto) =>
        new()
        {
            UniversityId = dto.UniversityId,
            Role = dto.Role,
            MustChangePassword = dto.MustChangePassword,
            AccessToken = dto.AccessToken,
            RefreshToken = dto.RefreshToken,
            AccessTokenExpiresAt = dto.AccessTokenExpiresAt
        };
}
