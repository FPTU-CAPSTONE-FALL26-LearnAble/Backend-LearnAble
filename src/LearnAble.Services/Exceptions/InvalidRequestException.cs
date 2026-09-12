namespace LearnAble.BE.Services.Exceptions;

public class InvalidRequestException : Exception
{
    public InvalidRequestException(string message)
        : base(message)
    {
    }
}
