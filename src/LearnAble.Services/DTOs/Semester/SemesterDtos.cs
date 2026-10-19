using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record SemesterDto(
    Guid SemesterId,
    Guid UniversityId,
    string SemesterCode,
    string SemesterName,
    string AcademicYear,
    DateOnly StartDate,
    DateOnly EndDate,
    SemesterStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateSemesterRequest(
    string SemesterCode,
    string SemesterName,
    string AcademicYear,
    DateOnly StartDate,
    DateOnly EndDate,
    Guid UniversityId = default);

public record UpdateSemesterRequest(
    string SemesterName,
    string AcademicYear,
    DateOnly StartDate,
    DateOnly EndDate);
