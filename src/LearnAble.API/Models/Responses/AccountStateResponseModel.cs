using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record AccountStateResponseModel(Guid UserId, UserRole Role, UserStatus Status, bool MustChangePassword, Guid Revision);
