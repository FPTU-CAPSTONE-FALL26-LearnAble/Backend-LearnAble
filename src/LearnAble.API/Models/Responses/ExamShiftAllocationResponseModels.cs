namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamShiftRoomAllocationResponseModel(Guid ScheduleId, BulkScheduleRoomPlanResponseModel Allocation);
public sealed record ExamShiftAllocationPlanResponseModel(Guid ShiftId, Guid RequestId, uint Revision, string ETag,
    bool IsValid, string? PlanHash, List<ExamShiftRoomAllocationResponseModel> Rooms, List<Guid> UnusedLecturerIds,
    List<BulkScheduleIssueResponseModel> Issues);
public sealed record ExamShiftAllocationAppliedResponseModel(Guid ShiftId, Guid RequestId, uint Revision, string ETag,
    string PlanHash, DateTimeOffset AppliedAt, List<ExamShiftRoomAllocationResponseModel> Rooms);
public sealed record ExamInvigilatorCandidateResponseModel(Guid LecturerId, string UserCode, string FullName, Guid? DepartmentId);
public sealed record ExamInvigilatorImportIssueResponseModel(int? RowNumber, string Column, string Code, string Message);
public sealed record ExamInvigilatorImportRowResponseModel(int RowNumber, string LecturerCode, Guid? LecturerId, string? FullName,
    bool IsValid, List<ExamInvigilatorImportIssueResponseModel> Errors);
public sealed record ExamInvigilatorImportValidationResponseModel(Guid ShiftId, string FileSha256, int TotalRows, int ValidRows,
    int InvalidRows, bool CanContinue, List<ExamInvigilatorImportRowResponseModel> Rows, List<ExamInvigilatorImportIssueResponseModel> Errors);
