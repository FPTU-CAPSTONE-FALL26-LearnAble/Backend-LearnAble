using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IFaceSignInService
{
    bool Available { get; }
    Task<FaceMatchDto> MatchAsync(IReadOnlyList<byte[]> frames, string clientIp, CancellationToken ct);
    Task<FaceSignInStatusDto> GetStatusAsync(CancellationToken ct);
    Task<FaceSignInStatusDto> SetConsentAsync(bool enabled, int policyVersion, CancellationToken ct);
}

public interface IFaceEmbeddingEngine
{
    bool Available { get; }
    string ModelVersion { get; }
    Task<FaceImageResult> ExtractAsync(byte[] image, bool loginFrame, CancellationToken ct);
    Task<string?> CheckPhotoAsync(byte[] image, CancellationToken ct) => Task.FromResult<string?>(null);
}

public interface IFaceLivenessChecker
{
    bool Available { get; }
    Task<FaceLivenessResult> CheckAsync(IReadOnlyList<byte[]> frames, CancellationToken ct);
}

public interface IFaceVectorProtector
{
    string Protect(Guid userId, Guid photoRevision, Guid consentRevision, string model, float[] vector);
    float[] Unprotect(Guid userId, Guid photoRevision, Guid consentRevision, string model, string encrypted);
}
