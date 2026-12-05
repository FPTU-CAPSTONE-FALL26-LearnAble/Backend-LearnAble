using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public static class GeneratedPassword
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
    public static string Create() => new(Enumerable.Range(0, 8).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());
}

public sealed record CredentialEmailPayload(string FullName, string UserCode, string Secret);

public sealed class CredentialEmailService(IEmailPayloadProtector protector, TimeProvider time) : ICredentialEmailService
{
    public CredentialEmail Create(AppUser user, string secret, string kind)
    {
        var now = time.GetUtcNow();
        var mail = new CredentialEmail { UserId = user.UserId, Recipient = user.Email, SecurityVersion = user.SecurityVersion,
            Kind = kind, CreatedAt = now, NextAttemptAt = now, ExpiresAt = now.AddHours(24) };
        mail.EncryptedPayload = protector.Protect(mail.Id, JsonSerializer.Serialize(new CredentialEmailPayload(user.FullName, user.UserCode, secret)));
        return mail;
    }
}
