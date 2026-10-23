namespace LearnAble.BE.Services.DTOs;

public sealed record UniversityLookupDto(Guid UniversityId, string Code, string Name, string ShortName, string Subdomain, string? LogoUrl, string? PrimaryColor);
