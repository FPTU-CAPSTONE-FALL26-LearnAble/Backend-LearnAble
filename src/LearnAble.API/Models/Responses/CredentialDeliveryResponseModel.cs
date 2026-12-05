namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record CredentialDeliveryResponseModel(string Status, int Attempts, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);
