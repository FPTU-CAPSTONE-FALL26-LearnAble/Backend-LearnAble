using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public class ChangeEnrollmentStatusRequestModel
{
    public EnrollmentStatus Status { get; set; }
}
