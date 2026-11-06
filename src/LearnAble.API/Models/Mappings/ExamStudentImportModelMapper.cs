using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamStudentImportModelMapper
{
    public static ExamStudentImportValidationResponseModel ToResponseModel(this ExamStudentImportValidationDto dto)
    {
        var rows = dto.Rows.Select(row => new ExamStudentImportRowResponseModel(row.RowNumber, row.StudentCode,
            row.StudentId, row.FullName, row.ExtraTimeMinutes, row.AccommodationNotes, row.IsValid,
            row.Errors.Select(MapIssue).ToList())).ToList();
        return new(dto.ExamSubjectId, dto.FileSha256, dto.TotalRows, dto.ValidRows, dto.InvalidRows, dto.CanContinue,
            rows, dto.Errors.Select(MapIssue).ToList());
    }

    private static ExamStudentImportIssueResponseModel MapIssue(ExamStudentImportIssueDto issue)
    {
        return new(issue.RowNumber, issue.Column, issue.Code, issue.Message);
    }
}
