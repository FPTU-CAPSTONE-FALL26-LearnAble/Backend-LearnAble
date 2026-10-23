namespace LearnAble.BE.Services.DTOs;

public record AudioFileDto(Guid AudioId, string OriginalFileName, string ContentType, long SizeBytes, DateTimeOffset UploadedAt);
