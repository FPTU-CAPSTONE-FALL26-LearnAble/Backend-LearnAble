namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record BulkGradingAssignmentResponseModel(Guid ScheduleId, Guid Revision, Guid LecturerId,
    int EligibleAttempts, int AssignedCount, int ReassignedCount, int UnchangedCount, int ReviewResetCount);
