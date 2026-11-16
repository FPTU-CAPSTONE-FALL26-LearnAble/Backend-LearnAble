using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;

/// <summary>The configured provider writes new packages; persisted key identities select the reader.</summary>
public sealed class ConfiguredExamKeyProtector(
    IOptions<ExamSealingSettings> settings,
    IExamKeyProtector kms,
    IExamKeyProtector server) : IExamKeyProtector
{
    public Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken cancellationToken) =>
        settings.Value.Provider switch
        {
            "ServerKey" => server.GenerateAsync(context, cancellationToken),
            "Kms" => kms.GenerateAsync(context, cancellationToken),
            _ => throw new FileStorageException("Exam encryption provider configuration is invalid.")
        };

    public Task<byte[]> UnwrapAsync(string keyId, byte[] wrapped, string context, CancellationToken cancellationToken) =>
        keyId.StartsWith(ServerExamKeyProtector.KeyIdPrefix, StringComparison.Ordinal)
            ? server.UnwrapAsync(keyId, wrapped, context, cancellationToken)
            : kms.UnwrapAsync(keyId, wrapped, context, cancellationToken);
}
