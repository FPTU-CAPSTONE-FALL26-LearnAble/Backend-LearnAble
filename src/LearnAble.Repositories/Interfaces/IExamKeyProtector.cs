namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamKeyProtector
{
    Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken cancellationToken);
    Task<byte[]> UnwrapAsync(
        string keyId,
        byte[] wrapped,
        string context,
        CancellationToken cancellationToken
    );
}
