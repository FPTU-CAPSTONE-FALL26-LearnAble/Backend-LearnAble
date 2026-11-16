using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;

/// <summary>Wraps a fresh per-package data key with a persistent server key; no plaintext keys are stored in the database.</summary>
public sealed class ServerExamKeyProtector(IOptions<ExamSealingSettings> settings) : IExamKeyProtector
{
    public const string KeyIdPrefix = "serverkey:";
    private const int WrappedLength = 1 + 12 + 16 + 32;

    private byte[] ReadMasterKey(string id)
    {
        if (!ExamSealingSettings.ValidKeyId(id) || !settings.Value.Keys.TryGetValue(id, out var encoded))
        {
            throw new FileStorageException("Exam encryption key is unavailable. Check server key configuration.");
        }
        byte[] key;
        try
        {
            key = Convert.FromBase64String(encoded);
        }
        catch (FormatException)
        {
            throw new FileStorageException("Exam encryption key configuration is invalid.");
        }
        if (key.Length == 32)
        {
            return key;
        }
        CryptographicOperations.ZeroMemory(key);
        throw new FileStorageException("Exam encryption key configuration is invalid.");
    }

    private static byte[] AssociatedData(string keyId, string context) =>
        Encoding.UTF8.GetBytes($"learnable:exam-data-key:v1\0{keyId}\0{context}");

    public Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = settings.Value.ActiveKeyId;
        var master = ReadMasterKey(id);
        var dataKey = RandomNumberGenerator.GetBytes(32);
        try
        {
            var keyId = KeyIdPrefix + id;
            // Version byte, 12-byte nonce, 16-byte authentication tag, 32-byte encrypted data key.
            var wrapped = new byte[WrappedLength];
            wrapped[0] = 1;
            RandomNumberGenerator.Fill(wrapped.AsSpan(1, 12));
            using var aes = new AesGcm(master, 16);
            aes.Encrypt(wrapped.AsSpan(1, 12), dataKey, wrapped.AsSpan(29), wrapped.AsSpan(13, 16), AssociatedData(keyId, context));
            return Task.FromResult((dataKey, wrapped, keyId));
        }
        catch
        {
            CryptographicOperations.ZeroMemory(dataKey);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(master);
        }
    }

    public Task<byte[]> UnwrapAsync(string keyId, byte[] wrapped, string context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!keyId.StartsWith(KeyIdPrefix, StringComparison.Ordinal) || wrapped.Length != WrappedLength || wrapped[0] != 1)
        {
            throw new CryptographicException("Invalid wrapped exam key.");
        }
        var master = ReadMasterKey(keyId[KeyIdPrefix.Length..]);
        var plaintext = new byte[32];
        try
        {
            using var aes = new AesGcm(master, 16);
            aes.Decrypt(wrapped.AsSpan(1, 12), wrapped.AsSpan(29), wrapped.AsSpan(13, 16), plaintext, AssociatedData(keyId, context));
            return Task.FromResult(plaintext);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(master);
        }
    }
}
