using System.Security.Cryptography;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class ExamPackageCipherTests
{
    private sealed class TestKeys : IExamKeyProtector
    {
        private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
        public Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken ct) => Task.FromResult((_key.ToArray(), new byte[] { 1 }, "test"));
        public Task<byte[]> UnwrapAsync(
        string keyId,
        byte[] wrapped,
        string context,
        CancellationToken ct
    ) => Task.FromResult(_key.ToArray());
    }

    [Fact]
    public async Task RoundTripRejectsTamperingAndDifferentVersionIdentity()
    {
        var cipher = new ExamPackageCipher(new TestKeys());
        var clear = "secret question and answer"u8.ToArray();
        var first = await cipher.EncryptAsync(clear, "school/version-1", default);
        var second = await cipher.EncryptAsync(clear, "school/version-1", default);
        Assert.NotEqual(first.Ciphertext, second.Ciphertext);
        Assert.Equal(clear, await cipher.DecryptAsync(first, "school/version-1", default));
        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => cipher.DecryptAsync(first, "school/version-2", default));
        first.Ciphertext[^1] ^= 1;
        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => cipher.DecryptAsync(first, "school/version-1", default));
    }

    [Fact]
    public async Task TruncatedPackageIsRejected()
    {
        var cipher = new ExamPackageCipher(new TestKeys());
        await Assert.ThrowsAsync<CryptographicException>(() => cipher.DecryptAsync(new(new byte[12], "test", [1]), "context", default));
    }
}
