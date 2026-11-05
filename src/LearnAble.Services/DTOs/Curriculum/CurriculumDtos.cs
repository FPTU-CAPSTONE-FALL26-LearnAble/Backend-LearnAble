using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record CurriculumDto(
    Guid CurriculumId,
    Guid MajorId,
    string CurriculumCode,
    string CurriculumName,
    string Version,
    short IntakeYear,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    CurriculumStatus Status,
    Guid? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);
public record CreateCurriculumRequest(
    Guid MajorId,
    string CurriculumCode,
    string CurriculumName,
    string Version,
    short IntakeYear,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);
public record UpdateCurriculumRequest(string CurriculumName, string Version, DateOnly? EffectiveFrom, DateOnly? EffectiveTo);
