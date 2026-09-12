namespace LearnAble.BE.Services.Exceptions;

public class DuplicateCodeException : Exception
{
    public DuplicateCodeException(string entityName, string code)
        : base($"{entityName} code '{code}' is already in use.")
    {
    }
}
