namespace LearnAble.BE.Services.DTOs;

public record SubjectDto(
    Guid SubjectId,
    Guid? DepartmentId,
    string SubjectCode,
    string SubjectNameEn,
    string? SubjectNameVi,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateSubjectRequest(
    Guid? DepartmentId,
    string SubjectCode,
    string SubjectNameEn,
    string? SubjectNameVi,
    string? Description);

public record UpdateSubjectRequest(
    string SubjectNameEn,
    string? SubjectNameVi,
    string? Description);
