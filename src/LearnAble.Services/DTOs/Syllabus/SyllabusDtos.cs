using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record SyllabusDto(
    Guid SyllabusId,
    Guid SubjectId,
    Guid? CreatedBy,
    UserRole AuthorRole,
    string SyllabusCode,
    string SyllabusName,
    string Version,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateSyllabusRequest(
    Guid SubjectId,
    string SyllabusCode,
    string SyllabusName,
    string Version,
    Guid CreatedBy,
    UserRole AuthorRole);

public record UpdateSyllabusRequest(
    string SyllabusName,
    string Version);
