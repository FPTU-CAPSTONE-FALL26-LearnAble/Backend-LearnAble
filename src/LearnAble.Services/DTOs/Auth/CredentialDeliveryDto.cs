namespace LearnAble.BE.Services.DTOs;

public sealed record CredentialDeliveryDto(string Status, int Attempts, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);
