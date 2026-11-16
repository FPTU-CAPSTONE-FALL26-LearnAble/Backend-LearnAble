namespace LearnAble.BE.Repositories.Exceptions;

public sealed class FileStorageException : Exception
{
    public FileStorageException() : base("File storage is unavailable. Check AWS configuration and bucket permissions.")
    {
    }

    public FileStorageException(string message) : base(message)
    {
    }
}
