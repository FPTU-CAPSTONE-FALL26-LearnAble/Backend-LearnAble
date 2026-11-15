namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record QuestionImageResponseModel(Guid ImageId, string OriginalFileName, string ContentType, long SizeBytes,
    int Width, int Height, string Description, int DisplayOrder, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string Url, DateTimeOffset ExpiresAt);
public sealed record QuestionImagesResponseModel(Guid QuestionId, Guid Revision, IReadOnlyList<QuestionImageResponseModel> Images);
