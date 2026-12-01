using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record UniversityContactReceiptResponseModel(Guid RequestId, UniversityContactStatus Status, DateTimeOffset CreatedAt);
public sealed record UniversityContactResponseModel(Guid RequestId, string UniversityName, string ContactName, string ContactEmail,
    string ContactPhone, string Message, UniversityContactStatus Status, string? AdminNote, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, Guid? UpdatedBy, Guid Revision);
