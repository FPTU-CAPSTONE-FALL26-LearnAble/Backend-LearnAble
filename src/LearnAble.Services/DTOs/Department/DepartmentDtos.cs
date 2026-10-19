namespace LearnAble.BE.Services.DTOs;

public record DepartmentDto(
    Guid DepartmentId,
    Guid UniversityId,
    string DepartmentCode,
    string DepartmentName,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateDepartmentRequest(
    string DepartmentCode,
    string DepartmentName,
    string? Description,
    Guid UniversityId = default);

public record UpdateDepartmentRequest(
    string DepartmentName,
    string? Description);
