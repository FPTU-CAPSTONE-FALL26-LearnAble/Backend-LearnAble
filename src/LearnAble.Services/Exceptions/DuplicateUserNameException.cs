namespace LearnAble.BE.Services.Exceptions;

public class DuplicateUserNameException : Exception
{
    public DuplicateUserNameException(string userName)
        : base($"User Name '{userName}' is already in use.")
    {
    }
}
