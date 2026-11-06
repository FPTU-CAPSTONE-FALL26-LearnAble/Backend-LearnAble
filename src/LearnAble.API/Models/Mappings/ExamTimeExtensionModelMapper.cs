using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamTimeExtensionModelMapper
{
    public static ExtendExamTimeRequest ToServiceDto(this ExtendExamTimeRequestModel model) => new(model.OperationId, model.AdditionalMinutes, model.Reason);
    public static ExamTimeExtensionStateResponseModel ToResponseModel(this ExamTimeExtensionStateDto dto) => new(dto.AttemptId, dto.EnrollmentId,
        dto.ScheduleId, dto.StudentId, dto.Status, dto.StartedAt, dto.DeadlineAt, dto.ShiftEndsAt, dto.ExtraTimeMinutes,
        dto.EnrollmentExtraTimeMinutes, dto.ServerNow, dto.RemainingSeconds, dto.CanExtend, dto.MaxAdditionalMinutes, dto.Revision);
    public static ExamTimeExtensionResultResponseModel ToResponseModel(this ExamTimeExtensionResultDto dto)
    {
        var operation = dto.Operation;
        return new(new(operation.OperationId, operation.AttemptId, operation.AdditionalMinutes, operation.PreviousDeadlineAt,
            operation.DeadlineAt, operation.TotalExtraTimeMinutes, operation.ExtendedAt, operation.ExtendedBy, operation.Reason), dto.Current.ToResponseModel());
    }
}
