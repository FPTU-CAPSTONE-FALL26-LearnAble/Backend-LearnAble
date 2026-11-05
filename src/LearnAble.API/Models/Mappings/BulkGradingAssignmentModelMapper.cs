using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class BulkGradingAssignmentModelMapper
{
    public static BulkAssignExamGraderRequest ToServiceDto(this BulkAssignExamGraderRequestModel model)
    {
        return new BulkAssignExamGraderRequest(model.LecturerId, model.OverwriteExisting, model.Note);
    }

    public static BulkGradingAssignmentResponseModel ToResponseModel(this BulkGradingAssignmentDto dto)
    {
        return new BulkGradingAssignmentResponseModel(dto.ScheduleId, dto.Revision, dto.LecturerId,
            dto.EligibleAttempts, dto.AssignedCount, dto.ReassignedCount, dto.UnchangedCount, dto.ReviewResetCount);
    }
}
