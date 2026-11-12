using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Interfaces;

namespace LearnAble.BE.Repositories.Storage;
/// <summary>AAD binds every package to its university and immutable version identity.</summary>
public sealed class ExamPackageCipher : IExamPackageCipher
{
    private readonly IExamKeyProtector _keys;
    public ExamPackageCipher(IExamKeyProtector keys)
    {
        _keys = keys;
    }

    public async Task<ProtectedExamPackage> EncryptAsync(byte[] plaintext, string context, CancellationToken cancellationToken)
    {
        var key = await _keys.GenerateAsync(context, cancellationToken);
        try
        {
            var nonce = RandomNumberGenerator.GetBytes(12);
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[16];
            using var aes = new AesGcm(key.Plaintext, 16);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(context));
            return new ProtectedExamPackage([..nonce, ..tag, ..ciphertext], key.KeyId, key.Wrapped);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key.Plaintext);
        }
    }

    public async Task<byte[]> DecryptAsync(ProtectedExamPackage package, string context, CancellationToken cancellationToken)
    {
        if (package.Ciphertext.Length < 28)
        {
            throw new CryptographicException("Invalid encrypted exam package.");
        }

        var key = await _keys.UnwrapAsync(package.KeyId, package.WrappedDataKey, context, cancellationToken);
        try
        {
            var plaintext = new byte[package.Ciphertext.Length - 28];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(package.Ciphertext.AsSpan(0, 12), package.Ciphertext.AsSpan(28), package.Ciphertext.AsSpan(12, 16), plaintext, Encoding.UTF8.GetBytes(context));
            return plaintext;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
