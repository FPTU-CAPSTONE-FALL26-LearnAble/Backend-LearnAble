namespace LearnAble.BE.Services.DTOs;

public sealed record StudentPhotoDto(string Url, DateTimeOffset ExpiresAt, Guid Revision);
