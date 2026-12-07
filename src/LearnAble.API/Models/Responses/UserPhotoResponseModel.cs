namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record UserPhotoResponseModel(string Url, DateTimeOffset ExpiresAt, Guid Revision);
