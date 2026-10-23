namespace LearnAble.BE.Services.DTOs;

public record AudioPlaybackDto(AudioFileDto Audio, string Url, DateTimeOffset ExpiresAt);
