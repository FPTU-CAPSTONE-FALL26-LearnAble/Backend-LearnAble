namespace LearnAble.BE.Services.DTOs;

public sealed record ExamStudentImportFile(string FileName, byte[] Content);
public sealed record ExamStudentImportIssueDto(int? RowNumber, string Column, string Code, string Message);
public sealed record ExamStudentImportSourceRow(int RowNumber, string StudentCode, int ExtraTimeMinutes,
    string? AccommodationNotes, List<ExamStudentImportIssueDto> Errors);
public sealed record ExamStudentImportDocument(string FileSha256, List<ExamStudentImportSourceRow> Rows,
    List<ExamStudentImportIssueDto> Errors);
public sealed record ExamStudentImportRowDto(int RowNumber, string StudentCode, Guid? StudentId, string? FullName,
    int ExtraTimeMinutes, string? AccommodationNotes, bool IsValid, List<ExamStudentImportIssueDto> Errors);
public sealed record ExamStudentImportValidationDto(Guid ExamSubjectId, string FileSha256, int TotalRows,
    int ValidRows, int InvalidRows, bool CanContinue, List<ExamStudentImportRowDto> Rows, List<ExamStudentImportIssueDto> Errors);
