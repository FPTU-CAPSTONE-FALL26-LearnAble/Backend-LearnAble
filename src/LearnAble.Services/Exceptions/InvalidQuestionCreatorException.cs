namespace LearnAble.BE.Services.Exceptions;

public class InvalidQuestionCreatorException : Exception
{
    public InvalidQuestionCreatorException(Guid userId, string role)
        : base($"User '{userId}' is no longer a valid '{role}'. Sign in again to refresh the access token.")
    {
    }
}
