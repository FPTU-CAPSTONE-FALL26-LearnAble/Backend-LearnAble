namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record UniversityLookupResponseModel(Guid UniversityId, string Code, string Name, string ShortName, string Subdomain, string? LogoUrl, string? PrimaryColor);
