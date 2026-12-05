using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace LearnAble.BE.API.Security;

public sealed class EmailPayloadProtector(IDataProtectionProvider provider) : IEmailPayloadProtector
{
    public string Protect(Guid id, string payload) => provider.CreateProtector("LearnAble.CredentialEmail.v1", id.ToString()).Protect(payload);
    public string Unprotect(Guid id, string payload) => provider.CreateProtector("LearnAble.CredentialEmail.v1", id.ToString()).Unprotect(payload);
}
