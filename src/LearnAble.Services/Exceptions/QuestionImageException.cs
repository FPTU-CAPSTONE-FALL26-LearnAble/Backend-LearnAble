namespace LearnAble.BE.Services.Exceptions;

public enum QuestionImageError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed, TooLarge }
public sealed class QuestionImageException(QuestionImageError error, string code, string message) : Exception(message)
{
    public QuestionImageError Error { get; } = error;
    public string Code { get; } = code;
}
