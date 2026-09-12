using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class ChangeEnrollmentStatusRequestModel
{
    public EnrollmentStatus Status { get; set; }
}
