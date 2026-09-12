namespace LearnAble.BE.Services.Exceptions;

public class DuplicateProfileException : Exception
{
    public DuplicateProfileException(string entityName, Guid userId)
        : base($"{entityName} already exists for user '{userId}'.")
    {
    }
}
