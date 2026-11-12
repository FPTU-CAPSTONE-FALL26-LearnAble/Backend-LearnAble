using Amazon.KeyManagementService;
using Amazon.KeyManagementService.Model;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;
public sealed class KmsExamKeyProtector : IExamKeyProtector
{
    private readonly IOptions<ExamSealingSettings> _settings;
    public KmsExamKeyProtector(IOptions<ExamSealingSettings> settings)
    {
        _settings = settings;
    }

    public async Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.Value.KmsKeyId))
        {
            throw new FileStorageException();
        }

        using var client = new AmazonKeyManagementServiceClient();
        try
        {
            var response = await client.GenerateDataKeyAsync(new GenerateDataKeyRequest { KeyId = _settings.Value.KmsKeyId, KeySpec = DataKeySpec.AES_256, EncryptionContext = new() { ["exam-version"] = context } }, cancellationToken);
            using (response.Plaintext)
            using (response.CiphertextBlob)
                return (response.Plaintext.ToArray(), response.CiphertextBlob.ToArray(), response.KeyId);
        }
        catch (Amazon.Runtime.AmazonServiceException)
        {
            throw new FileStorageException();
        }
        catch (Amazon.Runtime.AmazonClientException)
        {
            throw new FileStorageException();
        }
    }

    public async Task<byte[]> UnwrapAsync(
        string keyId,
        byte[] wrapped,
        string context,
        CancellationToken cancellationToken
    )
    {
        using var client = new AmazonKeyManagementServiceClient();
        using var input = new MemoryStream(wrapped, false);
        try
        {
            var response = await client.DecryptAsync(new DecryptRequest { KeyId = keyId, CiphertextBlob = input, EncryptionContext = new() { ["exam-version"] = context } }, cancellationToken);
            using (response.Plaintext)
                return response.Plaintext.ToArray();
        }
        catch (Amazon.Runtime.AmazonServiceException)
        {
            throw new FileStorageException();
        }
        catch (Amazon.Runtime.AmazonClientException)
        {
            throw new FileStorageException();
        }
    }
}
