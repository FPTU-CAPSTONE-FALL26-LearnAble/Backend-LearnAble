namespace LearnAble.BE.Services.DTOs;

public record MajorDto(
    Guid MajorId,
    Guid DepartmentId,
    string MajorCode,
    string MajorName,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateMajorRequest(
    Guid DepartmentId,
    string MajorCode,
    string MajorName,
    string? Description);

public record UpdateMajorRequest(
    string MajorName,
    string? Description);
