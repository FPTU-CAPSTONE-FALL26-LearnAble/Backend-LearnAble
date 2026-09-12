namespace LearnAble.BE.Services.DTOs;

public record SpecializationDto(
    Guid SpecializationId,
    Guid MajorId,
    string SpecializationCode,
    string SpecializationName,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateSpecializationRequest(
    Guid MajorId,
    string SpecializationCode,
    string SpecializationName,
    string? Description);

public record UpdateSpecializationRequest(
    string SpecializationName,
    string? Description);
