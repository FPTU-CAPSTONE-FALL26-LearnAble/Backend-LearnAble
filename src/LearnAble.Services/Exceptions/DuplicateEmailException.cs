namespace LearnAble.BE.Services.Exceptions;

public class DuplicateEmailException : Exception
{
    public DuplicateEmailException(string email)
        : base($"Email '{email}' is already registered.")
    {
    }
}
