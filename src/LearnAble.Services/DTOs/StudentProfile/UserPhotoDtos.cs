namespace LearnAble.BE.Services.DTOs;

public sealed record UserPhotoDto(string Url, DateTimeOffset ExpiresAt, Guid Revision, string? FaceCheck = null);
