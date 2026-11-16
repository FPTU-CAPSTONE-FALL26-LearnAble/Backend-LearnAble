using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
namespace LearnAble.BE.API.Security;

public sealed class AccountImportProtector(IDataProtectionProvider provider) : IAccountImportProtector
{
    private IDataProtector For(Guid batchId, string kind) => provider.CreateProtector("LearnAble.AccountImports.v1", batchId.ToString("N"), kind);
    public string Protect(Guid batchId, string kind, string value) => For(batchId, kind).Protect(value);
    public string Unprotect(Guid batchId, string kind, string value) => For(batchId, kind).Unprotect(value);
}
