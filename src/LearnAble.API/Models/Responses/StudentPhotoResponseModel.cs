namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record StudentPhotoResponseModel(string Url, DateTimeOffset ExpiresAt, Guid Revision);
