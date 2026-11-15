namespace LearnAble.BE.Services.DTOs;

public sealed record QuestionImageDto(Guid ImageId, string OriginalFileName, string ContentType, long SizeBytes,
    int Width, int Height, string Description, int DisplayOrder, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string Url, DateTimeOffset ExpiresAt);
public sealed record QuestionImagesDto(Guid QuestionId, Guid Revision, IReadOnlyList<QuestionImageDto> Images);
public sealed record NormalizedQuestionImage(byte[] Content, string FileName, string ContentType, string Extension,
    string Sha256, int Width, int Height);
