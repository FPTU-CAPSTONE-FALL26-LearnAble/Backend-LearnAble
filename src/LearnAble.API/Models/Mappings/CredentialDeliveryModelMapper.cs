using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class CredentialDeliveryModelMapper
{
    public static CredentialDeliveryResponseModel? ToResponseModel(this CredentialDeliveryDto? dto) => dto is null ? null : new(dto.Status, dto.Attempts, dto.CreatedAt, dto.SentAt);
}
