using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record LecturerProfileDto(
    Guid LecturerProfileId,
    Guid UserId,
    UserRole UserRole,
    Guid? DepartmentId,
    string? AcademicRank,
    string? OfficeRoom,
    DateOnly? HireDate,
    string? Bio,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateLecturerProfileRequest(
    Guid UserId,
    Guid? DepartmentId,
    string? AcademicRank,
    string? OfficeRoom,
    DateOnly? HireDate,
    string? Bio);

public record UpdateLecturerProfileRequest(
    Guid? DepartmentId,
    string? AcademicRank,
    string? OfficeRoom,
    DateOnly? HireDate,
    string? Bio);
