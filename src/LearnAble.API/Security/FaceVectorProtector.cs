using System.Text.Json;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace LearnAble.BE.API.Security;

public sealed class FaceVectorProtector(IDataProtectionProvider provider) : IFaceVectorProtector
{
    private IDataProtector Protector(Guid userId, Guid photo, Guid consent, string model) =>
        provider.CreateProtector("LearnAble.FaceVector.v1", userId.ToString("D"), photo.ToString("D"), consent.ToString("D"), model);
    public string Protect(Guid userId, Guid photoRevision, Guid consentRevision, string model, float[] vector) =>
        Protector(userId, photoRevision, consentRevision, model).Protect(JsonSerializer.Serialize(FaceVectorMath.Normalize(vector)));
    public float[] Unprotect(Guid userId, Guid photoRevision, Guid consentRevision, string model, string encrypted) =>
        FaceVectorMath.Normalize(JsonSerializer.Deserialize<float[]>(Protector(userId, photoRevision, consentRevision, model).Unprotect(encrypted))!);
}
