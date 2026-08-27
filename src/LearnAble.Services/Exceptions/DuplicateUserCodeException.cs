namespace LearnAble.BE.Services.Exceptions;

public class DuplicateUserCodeException : Exception
{
    public DuplicateUserCodeException(string userCode)
        : base($"User code '{userCode}' is already in use.")
    {
    }
}
