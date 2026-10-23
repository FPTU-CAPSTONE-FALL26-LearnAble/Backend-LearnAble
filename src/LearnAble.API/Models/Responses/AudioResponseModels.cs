namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record AudioFileResponseModel(Guid AudioId, string OriginalFileName, string ContentType, long SizeBytes, DateTimeOffset UploadedAt);
public sealed record AudioPlaybackResponseModel(AudioFileResponseModel Audio, string Url, DateTimeOffset ExpiresAt);
public sealed record MaterialFileLinkResponseModel(string Url, DateTimeOffset ExpiresAt);
