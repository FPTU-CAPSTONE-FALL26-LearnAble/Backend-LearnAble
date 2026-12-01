using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.Services.DTOs;
public sealed record CreateUniversityContactDto(string UniversityName, string ContactName, string ContactEmail, string ContactPhone, string Message);
public sealed record UpdateUniversityContactDto(UniversityContactStatus Status, string? AdminNote);
public sealed record UniversityContactReceiptDto(Guid RequestId, UniversityContactStatus Status, DateTimeOffset CreatedAt);
public sealed record UniversityContactDto(Guid RequestId, string UniversityName, string ContactName, string ContactEmail,
    string ContactPhone, string Message, UniversityContactStatus Status, string? AdminNote, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, Guid? UpdatedBy, Guid Revision);
