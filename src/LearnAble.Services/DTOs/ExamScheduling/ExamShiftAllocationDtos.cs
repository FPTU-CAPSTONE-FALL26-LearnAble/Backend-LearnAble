namespace LearnAble.BE.Services.DTOs;

public sealed record ExamShiftAllocationRequest(Guid RequestId, List<ExamEnrollmentSelection> Students,
    List<Guid> LecturerIds, int InvigilatorsPerRoom);
public sealed record ExamShiftRoomAllocationDto(Guid ScheduleId, BulkScheduleRoomPlanDto Allocation);
public sealed record ExamShiftAllocationPlanDto(Guid ShiftId, Guid RequestId, uint Revision, bool IsValid,
    string? PlanHash, List<ExamShiftRoomAllocationDto> Rooms, List<Guid> UnusedLecturerIds, List<BulkScheduleIssueDto> Issues);
public sealed record ExamShiftAllocationAppliedDto(Guid ShiftId, Guid RequestId, uint Revision, string PlanHash,
    DateTimeOffset AppliedAt, List<ExamShiftRoomAllocationDto> Rooms);
public sealed record ExamInvigilatorQuery(int Page = 1, int PageSize = 20, string? Search = null);
public sealed record ExamInvigilatorCandidateDto(Guid LecturerId, string UserCode, string FullName, Guid? DepartmentId);
public sealed record ExamInvigilatorImportFile(string FileName, byte[] Content);
public sealed record ExamInvigilatorImportIssueDto(int? RowNumber, string Column, string Code, string Message);
public sealed record ExamInvigilatorSourceRow(int RowNumber, string LecturerCode, List<ExamInvigilatorImportIssueDto> Errors);
public sealed record ExamInvigilatorImportDocument(string FileSha256, List<ExamInvigilatorSourceRow> Rows,
    List<ExamInvigilatorImportIssueDto> Errors);
public sealed record ExamInvigilatorImportRowDto(int RowNumber, string LecturerCode, Guid? LecturerId, string? FullName,
    bool IsValid, List<ExamInvigilatorImportIssueDto> Errors);
public sealed record ExamInvigilatorImportValidationDto(Guid ShiftId, string FileSha256, int TotalRows, int ValidRows,
    int InvalidRows, bool CanContinue, List<ExamInvigilatorImportRowDto> Rows, List<ExamInvigilatorImportIssueDto> Errors);
