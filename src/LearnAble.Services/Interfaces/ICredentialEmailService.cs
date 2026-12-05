using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ICredentialEmailService
{
    CredentialEmail Create(AppUser user, string secret, string kind);
}
public interface IEmailPayloadProtector
{
    string Protect(Guid id, string payload);
    string Unprotect(Guid id, string payload);
}
public interface ICredentialEmailSender
{
    Task<string> SendAsync(string recipient, CredentialEmailContent content, CancellationToken ct);
}
