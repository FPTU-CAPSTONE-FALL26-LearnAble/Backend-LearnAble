namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamPackageCipher
{
    Task<ProtectedExamPackage> EncryptAsync(byte[] plaintext, string context, CancellationToken cancellationToken);
    Task<byte[]> DecryptAsync(ProtectedExamPackage package, string context, CancellationToken cancellationToken);
}
