namespace LearnAble.BE.Services.Interfaces;

public sealed record GoogleIdentity(string Subject, string Nonce);

public interface IGoogleIdTokenValidator
{
    Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct);
}
