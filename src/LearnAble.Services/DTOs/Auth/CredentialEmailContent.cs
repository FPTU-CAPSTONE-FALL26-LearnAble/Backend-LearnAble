namespace LearnAble.BE.Services.DTOs;

public sealed record CredentialEmailContent(string Subject, string Text, string Html, string? MessageId = null);
