using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;
public static class AccountManagementModelMapper
{
    public static ResetPasswordRequest ToServiceDto(this ResetPasswordRequestModel m) => new(m.TemporaryPassword, m.Reason);
    public static CorrectUserRoleRequest ToServiceDto(this CorrectUserRoleRequestModel m) => new(m.Role!.Value, m.Reason);
    public static ChangePasswordRequest ToServiceDto(this ChangePasswordRequestModel m) => new(m.CurrentPassword, m.NewPassword);
    public static AccountStateResponseModel ToResponseModel(this AccountStateDto d) => new(d.UserId, d.Role, d.Status, d.MustChangePassword, d.Revision);
}
