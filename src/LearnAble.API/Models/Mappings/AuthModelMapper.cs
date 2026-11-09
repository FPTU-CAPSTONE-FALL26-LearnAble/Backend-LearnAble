using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class AuthModelMapper
{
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
