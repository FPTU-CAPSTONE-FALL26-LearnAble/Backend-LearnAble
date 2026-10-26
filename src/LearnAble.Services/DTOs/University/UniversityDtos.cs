using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record UniversityDto(
    Guid UniversityId,
    string Code,
    string Name,
    string ShortName,
    string NameEn,
    string? Address,
    string? Phone,
    string? ContactEmail,
    string? Website,
    string Subdomain,
    string EmailDomain,
    string Timezone,
    string? LogoUrl,
    string? PrimaryColor,
    UniversityStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);
public record CreateUniversityRequest(
    string Code,
    string Name,
    string ShortName,
    string NameEn,
    string? Address,
    string? Phone,
    string? ContactEmail,
    string? Website,
    string Subdomain,
    string EmailDomain,
    string Timezone,
    string? LogoUrl,
    string? PrimaryColor
);
public record UpdateUniversityRequest(
    string Name,
    string ShortName,
    string NameEn,
    string? Address,
    string? Phone,
    string? ContactEmail,
    string? Website,
    string Timezone,
    string? LogoUrl,
    string? PrimaryColor
);
