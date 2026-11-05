namespace LearnAble.BE.Services.DTOs;

public sealed record BulkAssignExamGraderRequest(Guid LecturerId, bool OverwriteExisting, string? Note);
public sealed record BulkGradingAssignmentDto(Guid ScheduleId, Guid Revision, Guid LecturerId,
    int EligibleAttempts, int AssignedCount, int ReassignedCount, int UnchangedCount, int ReviewResetCount);
