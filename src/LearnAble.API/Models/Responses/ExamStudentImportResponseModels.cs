namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamStudentImportIssueResponseModel(int? RowNumber, string Column, string Code, string Message);
public sealed record ExamStudentImportRowResponseModel(int RowNumber, string StudentCode, Guid? StudentId, string? FullName,
    int ExtraTimeMinutes, string? AccommodationNotes, bool IsValid, List<ExamStudentImportIssueResponseModel> Errors);
public sealed record ExamStudentImportValidationResponseModel(Guid ExamSubjectId, string FileSha256, int TotalRows,
    int ValidRows, int InvalidRows, bool CanContinue, List<ExamStudentImportRowResponseModel> Rows,
    List<ExamStudentImportIssueResponseModel> Errors);
